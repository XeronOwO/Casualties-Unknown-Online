using System;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

internal sealed class OperatingTable : MonoBehaviour
{
	internal const string Building = "asepticoperatingtable_building";
	private BuildingEntity _building = null!;
	private float _elapsed;
	private bool _ready;
	private int _shown = -1;
	private float _reservedAt;
	private bool _started;
	private GameObject? _lamp;
	private IDisposable? _occupancy;
	private Body? _observerBody;
	private bool _observerArms;
	private bool _observerTorso;

	internal Vector3 PatientPosition => transform.position + new Vector3(State.Right ? 0.5f : -0.5f, 2.1f, 0);
	internal float SecondsOccupied => Time.realtimeSinceStartup - _reservedAt;
	internal bool Reserve(CasualtiesCraftMod mod, ulong actor)
	{
		if (!State.Reserve(actor))
		{
			return false;
		}
		_occupancy = mod.Context.BuildingRuntime.TryReserveOccupant(actor);
		if (_occupancy == null)
		{
			State.Release(actor);
			return false;
		}
		_started = false;
		_reservedAt = Time.realtimeSinceStartup;
		return true;
	}

	internal bool Release(ulong actor)
	{
		if (!State.Release(actor))
		{
			return false;
		}
		ReleasePresentation();
		return true;
	}

	private void ReleasePresentation()
	{
		_started = false;
		_occupancy?.Dispose();
		_occupancy = null;
		if (_observerBody != null)
		{
			_observerBody.bodyAnimator.enabled = _observerTorso;
			_observerBody.armsAnimator.enabled = _observerArms;
			if (_observerBody.standing && _observerBody.alive && !_observerBody.sleeping)
			{
				_observerBody.bodyAnimator.Play("Grounded");
				_observerBody.armsAnimator.Play("Grounded");
			}
		}
		_observerBody = null;
	}

	// Only the owner simulates the procedure. A clone uses the same authored
	// pose without changing its health, sleeping, carry or ragdoll state.
	internal bool ShowPatient(CasualtiesCraftMod mod, Body body)
	{
		if (State.Patient == 0 || State.Patient == mod.Context.Session.LocalSteamId || !Active)
		{
			return false;
		}
		if (_observerBody != body)
		{
			if (!mod.Context.NativeApi.TryGetPlayerBodyOwner(body.GetInstanceID(), out var owner) || owner != State.Patient)
			{
				return false;
			}
			_observerBody = body;
			_observerArms = body.armsAnimator.enabled;
			_observerTorso = body.bodyAnimator.enabled;
			SurgeryPose.LieDown(body, this);
			body.armsAnimator.enabled = false;
			body.bodyAnimator.enabled = false;
		}
		return true;
	}

	private void LateUpdate()
	{
		if (_observerBody != null && Active && State.Patient != 0)
		{
			_observerBody.transform.position = PatientPosition;
		}
	}

	internal TableState State { get; } = new();
	internal string? Key { get; private set; }
	internal bool Active => _building != null && _building.health > 0 && !State.Removed;
	internal float Condition => State.Condition;

	private void Awake()
	{
		_building = GetComponent<BuildingEntity>();
		var use = gameObject.AddComponent<UsableObject>();
		use.didLangString = true;
		use.toggleString = GameBindings.Active!.Translate("building", Building + "_use");
	}

	private void Start()
	{
		GameBindings.Active?.Game?.Tables.Add(this);
		GameBindings.Active?.Buildings.Track(_building);
		_lamp = SurgeryLamp.Create(transform);
	}

	private void OnDestroy()
	{
		ReleasePresentation();
		var mod = GameBindings.Active;
		mod?.Game?.Tables.Remove(this);
		mod?.Buildings.Forget(_building);
	}

	private void Update()
	{
		if (!Active || GameBindings.Active is not { } mod || WorldGeneration.world == null
			|| !WorldGeneration.world.worldExists || WorldGeneration.world.generatingWorld || !mod.Context.Session.SessionActive)
		{
			Release(State.Patient);
			return;
		}
		var host = mod.Context.Session.IsHost;
		if (!_ready)
		{
			if (!host)
			{
				_elapsed -= Time.deltaTime;
				if (_elapsed <= 0)
				{
					_elapsed = 1;
					mod.Tables.RequestUse(this, "read");
				}
				return;
			}
			if (!mod.Context.WorldState.CanWrite || (Key = mod.Tables.Key(transform.position)) == null)
			{
				return;
			}
			if (mod.Context.WorldState.TryGet(Key, out var saved))
			{
				State.Restore(saved);
			}
			_ready = true;
			Refresh(mod);
			mod.Tables.Publish(this);
		}
		if (State.Patient == 0)
		{
			_started = false;
		}
		else if (host && SecondsOccupied > 120)
		{
			Release(State.Patient);
			mod.Tables.Publish(this);
		}
		else if (!_started && State.Patient == mod.Context.Session.LocalSteamId)
		{
			_started = true;
			if (mod.Game?.Begin(mod, this) != true)
			{
				mod.Tables.RequestUse(this, "leave");
			}
		}
		var lit = State.Patient != 0 && SecondsOccupied >= 3;
		if (_lamp != null && _lamp.activeSelf != lit)
		{
			_lamp.SetActive(lit);
		}
		if (host && Condition > 0)
		{
			State.Tick(Time.deltaTime);
			_elapsed += Time.deltaTime;
			if (_elapsed >= 1 || Condition == 0)
			{
				_elapsed = 0;
				Refresh(mod);
				mod.Tables.Publish(this);
			}
		}
	}

	internal void Project(ModValue value, ulong patient)
	{
		var previous = State.Patient;
		if (State.Restore(value, patient) && GameBindings.Active is { } mod)
		{
			if (previous != patient)
			{
				ReleasePresentation();
				_reservedAt = Time.realtimeSinceStartup;
			}
			if (patient != 0)
			{
				_occupancy ??= mod.Context.BuildingRuntime.TryReserveOccupant(patient);
			}
			_ready = true;
			Refresh(mod);
		}
	}

	private void Refresh(CasualtiesCraftMod mod)
	{
		transform.localScale = new Vector3(State.Right ? 1 : -1, 1, 1);
		var percent = Mathf.RoundToInt(Condition * 100);
		if (percent != _shown)
		{
			_shown = percent;
			_building.description = mod.Translate("building", Building + "dsc").Replace("<>", percent.ToString());
		}
	}

	internal void Dismantle(float condition)
	{
		var pack = Utils.Create(SurgeryActions.Table, transform.position, 0).GetComponent<Item>();
		pack.condition = condition;
		_building.health = 0;
	}

	public void OnUse()
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		if (body == null || !Active || !_ready || GameBindings.Active is not { } mod
			|| Vector2.Distance(transform.position, body.transform.position) >= 6 || !body.HoldingItem(body.handSlot))
		{
			return;
		}
		var held = body.GetItem(body.handSlot);
		if (State.Patient != 0)
		{
			PlayerCamera.main!.DoAlert(mod.Translate("other", "table_occupied"), false);
		}
		else if (held.id == "wrench")
		{
			mod.Tables.RequestUse(this, "remove");
		}
		else if (held.id == SurgeryActions.Kit)
		{
			if (mod.Journal.ChipRemoved || WorldGeneration.unchipped || !SurgeryActions.Assess(mod, body, held, Condition).CanStart)
			{
				body.talker.Talk(mod.Translate("other", "brainsurgery_refuse"));
				return;
			}
			mod.Tables.RequestUse(this, "operate");
		}
	}
}
