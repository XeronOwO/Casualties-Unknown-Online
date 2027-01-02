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

/// <summary>The mount identifies a fan even when the rotor is flying through another chunk.</summary>
internal sealed class FanMotionSync(IWorldControl world, ISessionControl session, WorldItemSimulation viewers)
{
	private const float MovingInterval = 0.05f;
	private static readonly AccessTools.FieldRef<FanTrap, float> Speed = AccessTools.FieldRefAccess<FanTrap, float>("spinSpeed");
	private static readonly AccessTools.FieldRef<FanTrap, float> DesiredSpeed = AccessTools.FieldRefAccess<FanTrap, float>("desiredSpinSpeed");
	private static readonly AccessTools.FieldRef<FanTrap, float> Phase = AccessTools.FieldRefAccess<FanTrap, float>("fanProgress");
	private static readonly AccessTools.FieldRef<FanTrap, bool> Detached = AccessTools.FieldRefAccess<FanTrap, bool>("dislodged");

	private sealed class Rotor(FanTrap fan)
	{
		internal readonly Rigidbody2D Body = fan.GetComponent<Rigidbody2D>();
		internal readonly EntityPosition? Key = BuildingEntityLookup.StableAddress(fan.GetComponent<BuildingEntity>());
		internal bool Flying;
		internal bool Moving;
		internal float NextSend;
		internal uint LastApplied;
	}

	private readonly record struct Sample(FanMotionMsg Motion, float Time);
	private readonly Dictionary<EntityPosition, Sample> _latest = [];
	private ConditionalWeakTable<FanTrap, Rotor> _rotors = new();
	private (ulong Epoch, int Layer)? _generation;
	private int _checkedFrame = -1;

	internal void Bind() => world.Hazards.FanMotionReceived += Receive;

	internal void Unbind()
	{
		world.Hazards.FanMotionReceived -= Receive;
		Reset();
	}

	internal void Reset()
	{
		_latest.Clear();
		_rotors = new();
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
			_generation = generation;
		}
	}

	private void Receive(EntityPosition key, FanMotionMsg motion)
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
		var rotor = _rotors.GetValue(fan, static f => new Rotor(f));
		if (rotor.Key is not { } key || rotor.Body == null)
		{
			return;
		}

		if (session.Role == SessionRole.Host)
		{
			Publish(fan, rotor, key);
		}
		else if (session.Role == SessionRole.Guest)
		{
			CheckLayer();
			if (_latest.TryGetValue(key, out var sample))
			{
				Follow(fan, rotor, sample);
			}
		}
	}

	private void Publish(FanTrap fan, Rotor rotor, EntityPosition key)
	{
		var flying = Detached(fan);
		var now = Time.unscaledTime;
		var body = rotor.Body;
		var moving = flying && (body.velocity.sqrMagnitude > 0.01f || Mathf.Abs(body.angularVelocity) > 1f);
		if (now < rotor.NextSend && rotor.Flying == flying && rotor.Moving == moving)
		{
			return;
		}

		rotor.Moving = moving;
		rotor.NextSend = now + (moving ? MovingInterval : 0.5f);
		rotor.Flying = flying;
		if (!flying && !viewers.HasRemoteViewer(fan.transform.position))
		{
			return;
		}

		world.Hazards.SendFanMotion(new FanMotionMsg
		{
			Target = KernelDomainWireMapper.ToWireEntityPosition(key),
			Sequence = unchecked((uint)Time.frameCount + 1),
			Detached = flying,
			Position = new(body.position.x, body.position.y),
			Velocity = new(body.velocity.x, body.velocity.y),
			Angle = body.rotation,
			AngularVelocity = body.angularVelocity,
			Phase = Phase(fan),
			Speed = Speed(fan),
		});
	}

	private static void Follow(FanTrap fan, Rotor rotor, Sample sample)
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
