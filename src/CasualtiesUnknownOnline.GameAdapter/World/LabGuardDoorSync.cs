using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The native proximity check produces readiness. The host alone spends
/// the door's shared budget and calls the native spawn.</summary>
internal sealed class LabGuardDoorSync(IWorldControl world, ISessionControl session, ILogger<LabGuardDoorSync> log)
{
	private const int ReinforcementCount = 5; // EndLabScript.Update on surgery timeout
	private const float RequestInterval = 0.4f;
	private const float AnimationDuration = 5f; // GuardSpawner.OnWillRenderObject
	private static readonly AccessTools.FieldRef<EndLabScript, float> SurgeryTimeLeft =
		AccessTools.FieldRefAccess<EndLabScript, float>("timeLeft");

	private sealed class DoorState(int remaining)
	{
		internal int Remaining = remaining;
		internal int Revision;
		internal bool Reinforced;
		internal float SpawnTime;
		internal float NextRequestTime;
	}

	private readonly Dictionary<GuardSpawner, DoorState> _state = [];
	private readonly Dictionary<Vector2, GuardSpawner> _positions = [];
	private EndLabScript? _lab;
	private GuardSpawner? _spawningDoor;

	internal void BindToSession() => world.LabGuardDoorReceived += OnReceived;

	internal void Unbind()
	{
		world.LabGuardDoorReceived -= OnReceived;
		Reset();
	}

	internal void Reset()
	{
		_state.Clear();
		_positions.Clear();
		_lab = null;
	}

	internal bool BeforeNativeSpawn(GuardSpawner door)
	{
		if (!session.SessionActive || ReferenceEquals(_spawningDoor, door) || !UseLiveLab())
		{
			return true;
		}

		if (!session.LocalInWorld || world.CurrentGeneration is null)
		{
			return false;
		}

		var state = StateOf(door);
		var reinforced = LocalAlarm(door);
		if (session.Role == SessionRole.Host)
		{
			TrySpawn(door, state, reinforced);
		}
		else if (Time.unscaledTime >= state.NextRequestTime)
		{
			state.NextRequestTime = Time.unscaledTime + RequestInterval;
			world.SendLabGuardDoor(new LabGuardDoorMsg
			{
				Position = PositionOf(door),
				Revision = state.Revision,
				Reinforced = reinforced,
			});
		}

		return false;
	}

	internal float OpenProgressForRendering(GuardSpawner door)
	{
		return _state.TryGetValue(door, out var state) && state.Revision > 0
			? Math.Max(door.openProgress, Math.Min(AnimationDuration, Time.time - state.SpawnTime))
			: door.openProgress;
	}

	private bool UseLiveLab()
	{
		var lab = EndLabScript.instance;
		if (!ReferenceEquals(_lab, lab))
		{
			Reset();
			_lab = lab;
		}

		return lab != null; // Unity object — ==
	}

	private bool LocalAlarm(GuardSpawner door) =>
		_lab != null && _lab.endGuardSpawner == door && _lab.doingEscape
		&& !_lab.doTimer && SurgeryTimeLeft(_lab) <= 0f; // Unity objects — ==

	private DoorState StateOf(GuardSpawner door)
	{
		if (!_state.TryGetValue(door, out var state))
		{
			state = new DoorState(door.guardsToSpawn);
			_state.Add(door, state);
		}

		return state;
	}

	private static NetVector2Msg PositionOf(GuardSpawner door) => new(door.transform.position.x, door.transform.position.y);

	private GuardSpawner? FindDoor(NetVector2Msg position)
	{
		if (_positions.Count == 0)
		{
			foreach (var door in Object.FindObjectsOfType<GuardSpawner>())
			{
				_positions[new Vector2(door.transform.position.x, door.transform.position.y)] = door;
			}
		}

		return _positions.TryGetValue(new Vector2(position.X, position.Y), out var matched) ? matched : null;
	}

	private void OnReceived(ulong sender, LabGuardDoorMsg message)
	{
		if (!UseLiveLab())
		{
			return;
		}

		var door = FindDoor(message.Position);
		if (door == null) // Unity object — ==
		{
			return;
		}

		var state = StateOf(door);
		if (session.Role == SessionRole.Host)
		{
			if (message.Revision != state.Revision || !TrySpawn(door, state, message.Reinforced))
			{
				Publish(door, state, sender);
			}

			return;
		}

		if (message.Revision < state.Revision)
		{
			return;
		}

		// A guest's own surgery can time out before the shared reinforcement
		// wave is activated. Keep its native readiness until the host receives it.
		state.Remaining = message.Remaining;
		state.Reinforced = message.Reinforced;
		door.guardsToSpawn = !state.Reinforced && LocalAlarm(door) ? ReinforcementCount : state.Remaining;
		if (message.Revision == state.Revision)
		{
			return;
		}

		state.Revision = message.Revision;
		state.SpawnTime = Time.time - message.OpenProgress;
		door.openProgress = message.OpenProgress;
		if (message.OpenProgress < AnimationDuration)
		{
			Sound.Play("endlabDoor", door.transform.position, false, true, null, 1f, 1f, false, false);
		}
	}

	private bool TrySpawn(GuardSpawner door, DoorState state, bool reinforced)
	{
		var activatesAlarm = reinforced && !state.Reinforced && _lab != null && _lab.endGuardSpawner == door; // Unity objects — ==
		var available = activatesAlarm ? ReinforcementCount : state.Remaining;
		door.guardsToSpawn = available;
		if (available <= 0 || (!activatesAlarm && state.Revision > 0 && Time.time - state.SpawnTime < door.minTimeBetweenSpawn))
		{
			return false;
		}

		_spawningDoor = door;
		try
		{
			door.CreateGuard();
		}
		finally
		{
			_spawningDoor = null;
		}

		state.Remaining = door.guardsToSpawn;
		state.Revision++;
		state.Reinforced |= activatesAlarm;
		state.SpawnTime = Time.time;
		var position = door.transform.position;
		log.LogInformation("[LabGuardDoor] ({X:F2},{Y:F2}) committed spawn {Revision}, remaining {Remaining}, reinforced {Reinforced}.",
			position.x, position.y, state.Revision, state.Remaining, state.Reinforced);
		Publish(door, state, 0);
		return true;
	}

	private void Publish(GuardSpawner door, DoorState state, ulong requester)
	{
		world.SendLabGuardDoor(new LabGuardDoorMsg
		{
			Position = PositionOf(door),
			Revision = state.Revision,
			Remaining = state.Remaining,
			Reinforced = state.Reinforced,
			OpenProgress = state.Revision == 0 ? door.openProgress : Time.time - state.SpawnTime,
		}, requester);
	}
}
