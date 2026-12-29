using System;
using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesCraft;

internal sealed class BowString : MonoBehaviour
{
	private Item _bow = null!;
	private SpriteRenderer _renderer = null!;
	private Sprite? _resting;
	private BowProfile _profile;
	private Item? _arrow;
	private Transform? _socket;
	private Vector3 _restPosition;
	private Quaternion _restRotation;
	private ulong _shaft;
	private int _frame;
	private int _used = -1;
	private float _time;
	private float _release;
	private Vector2 _velocity;

	internal static void Register(IModItemActions actions)
	{
		foreach (var id in new[] { "makeshiftbow", "metalbow", "titaniumbow" })
		{
			if (!actions.TryRegisterUse(id, Draw))
			{
				throw new InvalidOperationException($"Cannot register {id}.");
			}
		}
	}

	private void Awake()
	{
		_bow = GetComponent<Item>();
		_renderer = GetComponent<SpriteRenderer>();
		_profile = BowProfile.For(_bow.id);
	}

	private static void Draw(IModItemActionContext action)
	{
		if (GameBindings.Active is not { } mod || !ToolActions.Local(action, out var body, out var bow)
			|| !body.conscious || body.GetItem(body.handSlot) != bow || bow.condition <= 0f
			|| !bow.TryGetComponent<BowString>(out var draw) || draw._used == Time.frameCount)
		{
			return;
		}
		var slot = Archery.OtherHand(body.handSlot);
		if (slot < 0 || slot >= body.slots.Length)
		{
			return;
		}
		var arrow = body.GetItem(slot);
		if (arrow == null && body.slots[slot].canPickUp)
		{
			arrow = Load(body, slot, mod.UnrestrictedLoading.Value);
		}
		if (arrow == null || !Archery.Shaft(arrow.id))
		{
			return;
		}
		if (body.idleTime > 12f)
		{
			// The native seated clips loop until movement explicitly leaves them.
			// Starting a draw needs both arms above the floor even when aiming in place.
			LeaveIdle(body.bodyAnimator, "ExperimentSit");
			LeaveIdle(body.armsAnimator, "ArmsSit");
			body.standLerpTime = 0f;
		}
		body.idleTime = 0f;
		var aim = body.targetLookPos.x - body.transform.position.x;
		if (!body.forceNoMovement && Mathf.Abs(aim) > 0.01f && (aim > 0f) != body.isRight)
		{
			body.SwitchDir();
		}
		if (draw._arrow != arrow)
		{
			draw.Cancel();
			draw.Nock(arrow);
		}
		draw._used = Time.frameCount;
		draw._time += Time.deltaTime;
		draw._release = 0f;
		var tension = Archery.Tension(draw._time, body.skills.STRFrom10);
		var force = tension * draw._profile.Force;
		draw._velocity = body.ThrowVelocity(bow, force);
		// Preserve the original cost at 60 fps regardless of the local render rate.
		body.stamina -= force * 0.6f * Time.deltaTime;
		bow.SetCondition(bow.condition - Time.deltaTime * 0.1f * draw._profile.Wear);
		var frame = Archery.Frame(tension);
		if (draw._frame != frame)
		{
			mod.Bows.Change(draw._shaft, frame, 0f);
			draw.SetFrame(mod, frame);
		}
	}

	private static void LeaveIdle(Animator animator, string sitting)
	{
		var clips = animator.GetCurrentAnimatorClipInfo(0);
		if (clips.Length != 0 && clips[0].clip.name == sitting)
		{
			animator.Play("Grounded");
		}
	}

	private static Item? Load(Body body, int slot, bool unrestricted)
	{
		foreach (var gear in body.GetAllWearables())
		{
			if (gear.container == null || !Archery.CanLoad(gear.id, gear.container.itemsVisible, unrestricted))
			{
				continue;
			}
			foreach (Transform child in gear.transform)
			{
				if (child.TryGetComponent<Item>(out var arrow) && Archery.Shaft(arrow.id))
				{
					body.PickUpItem(arrow, slot);
					return body.GetItem(slot);
				}
			}
		}
		return null;
	}

	private void Nock(Item arrow)
	{
		_arrow = arrow;
		_shaft = arrow.GetComponent<IModItemIdentity>()?.Id ?? 0;
		_socket = arrow.transform.parent;
		_restPosition = arrow.transform.localPosition;
		_restRotation = arrow.transform.localRotation;
	}

	private void SetFrame(CasualtiesCraftMod mod, int frame)
	{
		if (_renderer.sprite == null || mod.Game == null)
		{
			return;
		}
		_resting ??= _renderer.sprite;
		_renderer.sprite = mod.Game.Bows.Get(_profile, frame, _resting);
		_frame = frame;
	}

	private void Cancel()
	{
		if (_frame != 0 && _used >= 0)
		{
			GameBindings.Active?.Bows.Change(_shaft, 0, 0f);
		}
		if (_arrow != null && _arrow.transform.parent == _socket && _socket != null)
		{
			_arrow.transform.localPosition = _restPosition;
			_arrow.transform.localRotation = _restRotation;
		}
		if (_resting != null && _renderer != null)
		{
			_renderer.sprite = _resting;
		}
		_arrow = null;
		_socket = null;
		_frame = 0;
		_time = _release = 0f;
		_used = -1;
		_shaft = 0;
		_velocity = Vector2.zero;
	}

	private void OnDisable() => Cancel();

	private void LateUpdate()
	{
		if (GameBindings.Active is not { } mod || PlayerCamera.main == null || _bow == null)
		{
			return;
		}
		var body = transform.parent == null ? null : GetComponentInParent<Body>();
		var slot = body == null ? -1 : Archery.OtherHand(body.handSlot);
		if (body == null || !body.conscious || slot < 0 || slot >= body.slots.Length
			|| body.GetItem(body.handSlot) != _bow || _bow.condition <= 0f)
		{
			if (_frame != 0)
			{
				Cancel();
			}
			return;
		}
		if (!body.forceNoMovement)
		{
			var forward = Vector2.right * (body.isRight ? 1f : -1f);
			transform.eulerAngles = new Vector3(0f, 0f, Vector2.SignedAngle(forward, body.targetLookPos - transform.position));
		}
		var arrow = body.GetItem(slot);
		if (body == PlayerCamera.main.body)
		{
			if (_frame == 0)
			{
				return;
			}
			if (arrow == null || arrow != _arrow || arrow.transform.parent != _socket)
			{
				Cancel();
				return;
			}
			if (_used != Time.frameCount && (_release += Time.deltaTime) >= Archery.Grace)
			{
				Shoot(mod, body, arrow);
				return;
			}
			Aim(arrow.transform, Archery.Tension(_time, body.skills.STRFrom10));
			return;
		}
		if (arrow == null || !Archery.Shaft(arrow.id) || !mod.Context.NativeApi.TryGetPlayerBodyOwner(body.GetInstanceID(), out var owner)
			|| mod.Bows.Seen(owner) is not { Frame: > 0 } pose || arrow.GetComponent<IModItemIdentity>()?.Id != pose.Shaft)
		{
			if (_frame != 0)
			{
				Cancel();
			}
			return;
		}
		if (_arrow != arrow)
		{
			Cancel();
			Nock(arrow);
		}
		if (_frame != pose.Frame)
		{
			SetFrame(mod, pose.Frame);
		}
		Aim(arrow.transform, pose.Frame / 3f);
	}

	private void Aim(Transform shaft, float tension)
	{
		var direction = transform.right * Mathf.Sign(transform.lossyScale.x);
		shaft.position = transform.position + (0.8f - 1.2f * Mathf.Sqrt(tension)) * direction;
		shaft.eulerAngles = new Vector3(0f, 0f, Vector2.SignedAngle(Vector2.right, direction) - 90f);
	}

	// Both the player's update and CUO's clone renderer use this native pose pass.
	// It has already calculated the aim angle. Set the stance before animation sampling.
	[HarmonyPatch(typeof(Body), "HandleVisuals")]
	private static class Raise
	{
		private static void Postfix(Body __instance)
		{
			if (GameBindings.Active != null && __instance.conscious && __instance.HoldingItem(__instance.handSlot)
				&& __instance.GetItem(__instance.handSlot).TryGetComponent<BowString>(out _))
			{
				__instance.armsAnimator.SetBool("gun", true);
			}
		}
	}

	private void Shoot(CasualtiesCraftMod mod, Body body, Item arrow)
	{
		if (_velocity.sqrMagnitude <= 0f || !arrow.TryGetComponent<ArrowFlight>(out var flight))
		{
			Cancel();
			return;
		}
		var speed = _velocity;
		var power = _profile.Power(body.handSlot);
		_shaft = arrow.GetComponent<IModItemIdentity>()?.Id ?? 0;
		mod.Bows.Change(_shaft, Archery.Released, power);
		_used = -1;
		flight.Launching = true;
		try
		{
			body.DropItem(arrow);
		}
		finally
		{
			flight.Launching = false;
			Cancel();
		}
		if (body.HoldingItem(arrow))
		{
			return;
		}
		arrow.rb.velocity = speed;
		arrow.rb.angularVelocity = 0f;
		arrow.rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
		body.rb.velocity += (body.rb.velocity - speed) * 0.25f * arrow.totalWeight;
		body.attackRot -= body.isRight ? 20f : -20f;
		Sound.Play("BSSwing" + Random.Range(1, 5), body.transform.position);
		_bow.SetCondition(_bow.condition - _profile.Wear);
	}

	[HarmonyPatch(typeof(PlayerCamera), "HandleThrowLine")]
	private static class Trajectory
	{
		private static void Postfix(PlayerCamera __instance)
		{
			var body = __instance.body;
			if (GameBindings.Active == null || body == null || !body.HoldingItem(body.handSlot)
				|| !body.GetItem(body.handSlot).TryGetComponent<BowString>(out var bow) || bow._frame == 0)
			{
				return;
			}
			var line = __instance.throwRenderer;
			line.enabled = true;
			var velocity = bow._velocity;
			Vector2 point = bow.transform.position;
			for (var i = 0; i < line.positionCount; i++)
			{
				point += velocity * Time.fixedDeltaTime;
				velocity += Physics2D.gravity * Time.fixedDeltaTime;
				line.SetPosition(i, point);
			}
		}
	}

	[HarmonyPatch(typeof(Body), nameof(Body.DropItem), typeof(Item))]
	private static class Drop
	{
		private static void Prefix(Body __instance, Item item)
		{
			if (GameBindings.Active is not { } mod || item == null || !__instance.HoldingItem(item))
			{
				return;
			}
			if (item.TryGetComponent<BowString>(out var bow))
			{
				bow.Cancel();
			}
			if (item.TryGetComponent<ArrowFlight>(out var flight) && !flight.Launching
				&& PlayerCamera.main != null && PlayerCamera.main.body == __instance)
			{
				mod.Bows.Change(item.GetComponent<IModItemIdentity>()?.Id ?? 0, Archery.Released, 10f);
			}
		}
	}
}
