using System.Collections.Generic;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>
/// Session-side buffer of one enemy's authoritative presentation state: the host
/// simulates the enemy (AI + physics) and writes this buffer; the guest reads it
/// to drive its frozen render copy. Only the presentation subset is held —
/// position / velocity / rotation / health + a few animation flags — NOT the AI
/// internal state (target / stun timers). No Unity references; the Game Adapter
/// converts at the boundary.
/// </summary>
public sealed class EnemyEntity(NetworkEntityId entityId)
{
	public NetworkEntityId EntityId { get; set; } = entityId;

	public NetVector2 Position { get; set; }

	/// <summary>
	/// The host's MATCH HINT: where this enemy stood when the host first bound
	/// it. It is a reuse hint only — the guest pairs a row to a local copy by
	/// prefab and this hint, and a row outside the reuse radius is materialized
	/// at <see cref="Position"/> rather than failing. It is not an identity and
	/// never decides whether an enemy is bound. The host records it at bind
	/// time; <see cref="EnemyKernelRestoreProjection"/> never overwrites it, and
	/// the 20 Hz stream (which carries no hint) preserves it.
	/// </summary>
	public NetVector2 SpawnPosition { get; set; }

	public NetVector2 Velocity { get; set; }

	/// <summary>Facing (z euler angle, degrees — the Rigidbody2D rotation).</summary>
	public float Rotation { get; set; }

	// Native corpses can keep taking damage. They are still present, with zero
	// remaining health, until the game removes them. Invalid floats stay invalid.
	public float Health
	{
		get;
		set => field = value < 0f && !float.IsInfinity(value) ? 0f : value;
	}

	/// <summary>True while the enemy presents a stunned/stuck pose (SpiderHandler.stunTime &gt; 0, CrystalEnemy.stuck).</summary>
	public bool Stunned { get; set; }

	/// <summary>The prefab id (BuildingEntity.id) the receiving side must instantiate when it has no local copy of a runtime-created enemy.</summary>
	public string PrefabId { get; set; } = string.Empty;

	/// <summary>True when this enemy was created at RUNTIME (outside generation) — the late-joiner snapshot carries it as an EnemySpawnEntryMsg so a fresh member can materialize the copy.</summary>
	public bool RuntimeSpawned { get; set; }

	/// <summary>
	/// The runtime-creation identity of this animal (the <c>RuntimeEntityCreation</c>
	/// marker on the host's own copy), when it rode the entity-creation channel.
	/// The host publishes it with the runtime-spawn fact so the late-joiner
	/// backfill copy carries the same identity as the live copy — a surviving
	/// live re-report then binds by key instead of duplicating the animal.
	/// Null when the host cannot attribute the spawn to a creation record.
	/// </summary>
	public RuntimeEntityKey? CreationKey { get; set; }

	public GuardSpawnSettingsMsg? GuardSettings { get; set; }

	/// <summary>
	/// True when this enemy carries a presentation tint (a runtime-created
	/// crystalenemy — the mimic's trigger-side SetColor, CrystalMimic.cs:32/46).
	/// The HOST captures the exact post-SetColor color so the receiving side can
	/// write its copy to match without re-rolling the per-side random jitter.
	/// </summary>
	public bool HasTint { get; set; }

	/// <summary>The exact host-captured RGBA (only meaningful when <see cref="HasTint"/> is true).</summary>
	public NetColorRgba TintColor { get; set; }

	/// <summary>The exact host-captured light intensity (CrystalEnemy.cs:215 — only meaningful when <see cref="HasTint"/> is true).</summary>
	public float TintLightIntensity { get; set; }

	/// <summary>
	/// Host-captured spider leg IK targets (IKHandle.targetPos, world space) for
	/// this enemy's crawl presentation. Null for non-spider enemies; the body
	/// positions/rotations of the legs are otherwise already carried by the
	/// entity transform, so only the target positions travel.
	/// </summary>
	public List<NetVector2>? SpiderLegTargets { get; set; }

	/// <summary>
	/// Host-captured CrystalEnemy wind-up progress in seconds (0 = no telegraph;
	/// > 0 = the pre-lunge line is visible). Only meaningful for crystal
	/// enemies; the receiver reproduces the line fade from this absolute value.
	/// </summary>
	public float CrystalWindupAmount { get; set; }

	/// <summary>
	/// Host-captured end point of the CrystalEnemy telegraph line (world space).
	/// Null when no line is active; the start point is the entity transform,
	/// which is already position-synced.
	/// </summary>
	public NetVector2? CrystalLineEnd { get; set; }

	public WireGuardPose? Guard { get; set; }

	/// <summary>Domain → wire; the reverse applies via <see cref="EnemyStateMsg.ApplyTo"/>.</summary>
	public EnemyStateMsg ToEnemyStateMsg() => new()
	{
		Id = EntityId.ToNetworkEntityIdMsg(),
		Position = Position.ToNetVector2Msg(),
		SpawnPosition = SpawnPosition.ToNetVector2Msg(),
		PrefabId = PrefabId,
		Velocity = Velocity.ToNetVector2Msg(),
		Rotation = Rotation,
		Health = Health,
		PresentationFlags = Stunned ? EnemyStateMsg.FlagStunned : 0u,
		SpiderLegTargets = SpiderLegTargets?.ConvertAll(t => t.ToNetVector2Msg()),
		CrystalWindupAmount = CrystalWindupAmount,
		CrystalLineEnd = CrystalLineEnd?.ToNetVector2Msg(),
		Guard = Guard,
	};

	/// <summary>The runtime-spawn backfill entry (only meaningful when <see cref="RuntimeSpawned"/> is true).</summary>
	public EnemySpawnEntryMsg ToEnemySpawnEntryMsg() => new()
	{
		Id = EntityId.ToNetworkEntityIdMsg(),
		PrefabId = PrefabId,
		Position = Position.ToNetVector2Msg(),
		Rotation = Rotation,
		HasTint = HasTint,
		TintColor = TintColor.ToNetColorRgbaMsg(),
		LightIntensity = TintLightIntensity,
		CreationKey = CreationKey?.ToKeyMsg(),
		GuardSettings = GuardSettings,
	};
}
