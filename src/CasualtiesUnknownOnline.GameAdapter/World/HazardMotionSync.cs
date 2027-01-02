using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Follow a moving hazard by its original mount or creation key across chunk boundaries.</summary>
internal sealed class HazardMotionSync(IWorldControl world, ISessionControl session, WorldItemSimulation viewers)
{
	private const float MovingInterval = 0.05f;
	private static readonly AccessTools.FieldRef<FanTrap, float> Speed = AccessTools.FieldRefAccess<FanTrap, float>("spinSpeed");
	private static readonly AccessTools.FieldRef<FanTrap, float> DesiredSpeed = AccessTools.FieldRefAccess<FanTrap, float>("desiredSpinSpeed");
	private static readonly AccessTools.FieldRef<FanTrap, float> Phase = AccessTools.FieldRefAccess<FanTrap, float>("fanProgress");
	private static readonly AccessTools.FieldRef<FanTrap, bool> Detached = AccessTools.FieldRefAccess<FanTrap, bool>("dislodged");

	private sealed class TrackedBody(Component source)
	{
		internal readonly Rigidbody2D Body = source.GetComponent<Rigidbody2D>();
		internal readonly BuildingEntity Building = source.GetComponent<BuildingEntity>();
		internal readonly EntityPosition? Key = BuildingEntityLookup.StableAddress(source.GetComponent<BuildingEntity>());
		internal bool Flying;
		internal bool Moving;
		internal float NextSend;
		internal uint LastApplied;
	}

	private readonly record struct Sample(HazardMotionMsg Motion, float Time);
	private readonly Dictionary<EntityPosition, Sample> _latest = [];
	private ConditionalWeakTable<Component, TrackedBody> _states = new();
	private (ulong Epoch, int Layer)? _generation;
	private int _checkedFrame = -1;

	internal void Bind() => world.Hazards.HazardMotionReceived += Receive;

	internal void Unbind()
	{
		world.Hazards.HazardMotionReceived -= Receive;
		Reset();
	}

	internal void Reset()
	{
		_latest.Clear();
		_states = new();
		_generation = null;
		_checkedFrame = -1;
	}

	private void CheckLayer()
	{
		if (_checkedFrame == Time.frameCount)
		{
			return;
		}

		_checkedFrame = Time.frameCount;
		(ulong, int)? generation = world.CurrentGeneration is { } current ? (current.RunEpoch, current.LayerIndex) : null;
		if (_generation != generation)
		{
			_latest.Clear();
			_states = new();
			_generation = generation;
		}
	}

	private void Receive(EntityPosition key, HazardMotionMsg motion)
	{
		CheckLayer();
		if (!_latest.TryGetValue(key, out var previous) || motion.Sequence > previous.Motion.Sequence)
		{
			_latest[key] = new(motion, Time.time);
		}
	}

	internal void Update(FanTrap fan)
	{
		if (!session.LocalInWorld || WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
		{
			return;
		}

		// Wait until Update so both Start methods have assigned the original
		// mount or creation key. Receiving a sample never creates an object.
		CheckLayer();
		var rotor = _states.GetValue(fan, static f => new TrackedBody(f));
		if (rotor.Key is not { } key || rotor.Body == null)
		{
			return;
		}

		if (session.Role == SessionRole.Host)
		{
			Publish(rotor, key, Detached(fan), fan);
		}
		else if (session.Role == SessionRole.Guest)
		{
			if (_latest.TryGetValue(key, out var sample))
			{
				Follow(fan, rotor, sample);
			}
		}
	}

	internal bool BeforeUpdate(TechballScript capsule)
	{
		if (!session.LocalInWorld || WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
		{
			return false;
		}

		CheckLayer();
		var state = _states.GetValue(capsule, static c => new TrackedBody(c));
		if (state.Key is not { CreationSequence: > 0, PrefabId: "techball" } key)
		{
			return true;
		}

		var body = state.Body;
		if (session.Role == SessionRole.Host)
		{
			if (body.constraints == RigidbodyConstraints2D.FreezeAll && viewers.HasRemoteWithin(body.position, 12f))
			{
				body.constraints = RigidbodyConstraints2D.None;
			}
			return true;
		}

		if (session.Role == SessionRole.Guest && _latest.TryGetValue(key, out var sample))
		{
			var motion = sample.Motion;
			var fresh = state.LastApplied != motion.Sequence;
			state.Building.ignoreBodyOptimize = true;
			body.bodyType = RigidbodyType2D.Kinematic;
			body.constraints = motion.Detached ? RigidbodyConstraints2D.None : RigidbodyConstraints2D.FreezeAll;
			var age = Time.time - sample.Time;
			// Keep native impacts on the local body. Stop extrapolation if the stream stalls.
			body.velocity = age <= MovingInterval ? new Vector2(motion.Velocity.X, motion.Velocity.Y) : Vector2.zero;
			body.angularVelocity = age <= MovingInterval ? motion.AngularVelocity : 0f;
			FollowPose(body, sample, state.LastApplied == 0);
			if (fresh && motion.BounceVolume > 0f && age <= 0.15f)
			{
				Sound.Play("techbounce", body.position, false, true, capsule.transform, motion.BounceVolume, 1f, false, false);
			}
			state.LastApplied = motion.Sequence;
		}
		return false;
	}

	internal void AfterUpdate(TechballScript capsule, float bounceVolume)
	{
		if (session.Role == SessionRole.Host && _states.TryGetValue(capsule, out var state)
			&& state.Key is { CreationSequence: > 0, PrefabId: "techball" } key)
		{
			Publish(state, key, state.Body.constraints != RigidbodyConstraints2D.FreezeAll, null, bounceVolume);
		}
	}

	private void Publish(TrackedBody rotor, EntityPosition key, bool flying, FanTrap? fan, float bounceVolume = 0f)
	{
		var now = Time.unscaledTime;
		var body = rotor.Body;
		var moving = flying && (body.velocity.sqrMagnitude > 0.01f || Mathf.Abs(body.angularVelocity) > 1f);
		if (bounceVolume == 0f && now < rotor.NextSend && rotor.Flying == flying && rotor.Moving == moving)
		{
			return;
		}

		rotor.Moving = moving;
		rotor.NextSend = now + (moving ? MovingInterval : 0.5f);
		rotor.Flying = flying;
		if (!flying && fan != null && !viewers.HasRemoteViewer(fan.transform.position))
		{
			return;
		}

		world.Hazards.SendHazardMotion(new HazardMotionMsg
		{
			Target = KernelDomainWireMapper.ToWireEntityPosition(key),
			Sequence = unchecked((uint)Time.frameCount + 1),
			Detached = flying,
			Position = new(body.position.x, body.position.y),
			Velocity = new(body.velocity.x, body.velocity.y),
			Angle = body.rotation,
			AngularVelocity = body.angularVelocity,
			Phase = fan != null ? Phase(fan) : 0f,
			Speed = fan != null ? Speed(fan) : 0f,
			BounceVolume = bounceVolume,
		});
	}

	private static void Follow(FanTrap fan, TrackedBody rotor, Sample sample)
	{
		var motion = sample.Motion;
		var age = Mathf.Clamp(Time.time - sample.Time, 0f, MovingInterval);
		if (motion.Sequence != rotor.LastApplied)
		{
			rotor.LastApplied = motion.Sequence;
			Speed(fan) = DesiredSpeed(fan) = motion.Speed;
			Phase(fan) = Mathf.Repeat(motion.Phase + age * motion.Speed, 1f);
		}

		if (!motion.Detached)
		{
			return;
		}

		var body = rotor.Body;
		var first = !rotor.Flying;
		if (first)
		{
			rotor.Flying = true;
			Detached(fan) = true;
			body.bodyType = RigidbodyType2D.Kinematic;
		}

		FollowPose(body, sample, first);
	}

	private static void FollowPose(Rigidbody2D body, Sample sample, bool first)
	{
		var motion = sample.Motion;
		var age = Mathf.Clamp(Time.time - sample.Time, 0f, MovingInterval);
		// Advance at most one sample when packets stop. Snap the first pose
		// on entry so a rejoining player never sees a sweep from the old seat.
		var point = new Vector2(motion.Position.X, motion.Position.Y)
			+ new Vector2(motion.Velocity.X, motion.Velocity.Y) * age;
		var blend = first || (point - body.position).sqrMagnitude > 9f
			? 1f : 1f - Mathf.Exp(-45f * Time.unscaledDeltaTime);
		body.position = Vector2.Lerp(body.position, point, blend);
		body.rotation = Mathf.LerpAngle(body.rotation, motion.Angle + motion.AngularVelocity * age, blend);
	}
}
