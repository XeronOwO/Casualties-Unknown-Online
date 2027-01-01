using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Guest-side replay of a trap event (the host's relay): the pure-visual
/// explosion five-piece (sound/particle/blastmark/shake — WorldGeneration.cs:
/// 3965-3970, the no-side-effect part), the real-body effect segment
/// (ExplosionBodyEffect — standing near a replayed blast hurts), and the
/// entity consumption (exploded = true + health = 0 + RemoteEntityDeath — the
/// destroy happens through the existing remote-death path: no drop roll, no
/// local crater). Never calls CreateExplosion itself — the crater rides the
/// SetBlock relay and a local call would double-blast the local world.
/// </summary>
internal sealed class TrapVisualReplay(ItemKernelAuthority kernel, ISessionControl session, ILogger<TrapVisualReplay> log)
{
	private readonly ILogger<TrapVisualReplay> _log = log;

	private bool ReplayBearTrap(Vector2 position, EntityEventKind kind, bool live)
	{
		var trap = TrapEffectApplier.FindTrap<BearTrap>(position);
		if (!live && trap == null)
		{
			var world = WorldGeneration.world;
			if (TrapStateProfiles.BearTrapDestroyed(kernel.QueryWorldEntities(), position.x, position.y)
				|| (world != null && world.GetBlock(GeneratedBuildingMount.BearTrapSeat(world, position)) == 0))
			{
				return true;
			}

			// The guest receives the checkpoint before the host's current layout.
			// Its layout pass restores the pose on materialization. No write yet.
			if (session.Role == SessionRole.Guest)
			{
				_log.LogDebug("[TrapCheckpoint] waiting for layout to resolve {Kind} at {Pos}.", kind, position);
				return false;
			}
		}

		return ReplayState(position, kind, t => kind == EntityEventKind.BearTrapClamped
			? TrapStateActions.ApplyBearTrapClamped(t, live) : TrapStateActions.ApplyBearTrapReleased(t, live), () => trap);
	}

	/// <summary>
	/// Replay one trap fact onto the local world.
	///
	/// Returns whether the row reached the live world, which is what the restore's
	/// live-write account counts (<see cref="TrapActionVerdict"/> is the rule): a
	/// STATE row that found no entity of its kind is a REFUSED row (the regenerated
	/// layer diverged from the cut, and the fact is not represented anywhere), a row
	/// the guard dropped because the local copy already carries that state counts as
	/// applied — the state IS in the world — and a row whose entity cannot carry the
	/// fact at all (the action's NOT APPLICABLE verdict: e.g. a crystal with no mimic
	/// effect at all) is REFUSED like a missing entity, because the fact exists
	/// nowhere. A one-shot CONSUMPTION row is the exception: a consumed trap that is
	/// absent is applied, because a trap that is not there cannot be armed — its
	/// absence IS the consumed state (a runtime-staged or player-placed mine never
	/// returns in the regenerated layer; 2026-11-17 reading, see the design page).
	/// </summary>
	internal bool Replay(EntityEventKind kind, Vector2 position, byte extra, float elapsedSeconds = 0f, bool liveEvent = true, bool exactPlacement = false, Vector2? blastPoint = null)
	{
		switch (kind)
		{
			case EntityEventKind.MinePressed:
				return ReplayState<MineScript>(position, kind, MineStateActions.ApplyPress);
			case EntityEventKind.MineExploded:
				return ReplayMineExplosion(position, liveEvent);
			case EntityEventKind.ShuttleDoorOpened:
				return ReplayShuttleDoor(position, elapsedSeconds, liveEvent);
			case EntityEventKind.LifepodHeatChanged:
				return ReplayState<LifepodController>(position, kind, c => TrapStateActions.ApplyHeat(c, extra));
			case EntityEventKind.LifepodShowerActivated:
				return ReplayState<LifepodController>(position, kind, TrapStateActions.ApplyShower);
			case EntityEventKind.BioTerminalUnlocked:
				return ReplayState<BioTerminalScript>(position, kind, TrapStateActions.ApplyBioTerminal);
			case EntityEventKind.BatteryInserted:
				return exactPlacement && ReplayState(position, kind, TrapStateActions.ApplyBattery,
					() => BatteryChargerSync.Find(position.x, position.y));
			case EntityEventKind.SpikeStabbed:
				return ReplayState<SpikeStabberScript>(position, kind, liveEvent ? TrapStateActions.ApplySpike : TrapStateActions.RestoreSpentSpike);
			case EntityEventKind.BearTrapClamped:
			case EntityEventKind.BearTrapReleased:
				return ReplayBearTrap(position, kind, liveEvent);
			case EntityEventKind.StalactiteDropped:
				return ReplayState<StalactiteDropper>(position, kind, TrapStateActions.ApplyStalactite);
			case EntityEventKind.GeyserActivated:
				return ReplayState<GeyserScript>(position, kind, TrapStateActions.ApplyGeyser);
			case EntityEventKind.KeypadPressed:
				if (liveEvent)
				{
					TrapStateActions.PlayKeypadTone(position, extra);
				}
				return true;
			case EntityEventKind.SoundCannonCharging:
				if (liveEvent)
				{
					SoundCannonCue.Replay(position);
				}
				return true;
			case EntityEventKind.SoundCannonFired:
				return ReplayState<SoundCannon>(position, kind, TrapStateActions.ApplySoundCannon);
			case EntityEventKind.CaveTicksSpawned:
				var nest = TrapEffectApplier.FindTrap<CaveTickSpawner>(position);
				return (!liveEvent && nest == null)
					|| ReplayState(position, kind, n => TrapStateActions.ApplyCaveTicks(n, liveEvent), () => nest);
			case EntityEventKind.CrystalFragileBroken:
				// The layout or an earlier checkpoint can already have removed this placement.
				var crystal = CrystalStateActions.Find(position, "CrystalFragile");
				if (crystal == null && !liveEvent)
				{
					return true;
				}
				return ReplayState(position, kind, CrystalStateActions.ApplyCrystalFragile, () => crystal);
			case EntityEventKind.TurretSelfDestructed:
				return ReplayTurretSelfDestructed(position, liveEvent);
			case EntityEventKind.BarbedFenceHit:
				return ReplayState<BarbedFence>(position, kind, TrapStateActions.ApplyBarbedFence);
			case EntityEventKind.CoilShocked:
				return ReplayState<CoilScript>(position, kind, TrapStateActions.ApplyCoil);
			case EntityEventKind.CactusHit:
				return ReplayState<CactusScript>(position, kind, TrapStateActions.ApplyCactus);
			case EntityEventKind.JumpPadLaunched:
				return ReplayState<JumpPadScript>(position, kind, pad => TrapStateActions.ApplyJumpPad(pad, limb: extra == 0));
			case EntityEventKind.BananaPlantSlip:
				return ReplayState<BananaPlantSlip>(position, kind, TrapStateActions.ApplyBananaSlip);
			case EntityEventKind.CrystalElectricShocked:
				return ReplayState<CrystalBehaviour>(position, kind, CrystalStateActions.ApplyCrystalElectric);
			case EntityEventKind.TurretFired:
				return ReplayState<TurretScript>(position, kind, turret => TrapStateActions.ApplyTurretFired(turret, extra));
			case EntityEventKind.CrystalUnstableTicked:
				// The transient ticking start — replay the 5 s pre-explosion
				// visual (sound + glow ramp + jitter) WITHOUT writing the
				// crystal's timerStarted/timer latches (the local copy must not
				// count down and explode naturally — CrystalUnstableExploded
				// owns the consumption). The CrystalTickingReplay component
				// IS the duplicate guard.
				return ReplayState<CrystalBehaviour>(position, kind, CrystalStateActions.ApplyCrystalUnstableTicked);
			case EntityEventKind.CrystalUnstableExploded:
				return ReplayCrystalUnstableExplosion(position, liveEvent, blastPoint ?? position);
			case EntityEventKind.CrystalMetamorphicTriggered:
				var metamorphic = CrystalStateActions.Find(position, "CrystalMetamorphic");
				return (metamorphic == null && !liveEvent) || ReplayState(position, kind, CrystalStateActions.ApplyCrystalMetamorphic, () => metamorphic);
			case EntityEventKind.CrystalMimicTriggered:
				// Live relay: consume the latch + play the original 2D laugh.
				// Late-joiner snapshot (ElapsedSeconds > 0): latch only — an old
				// laugh must not fire over the joining player.
				var mimic = CrystalStateActions.Find(position, "CrystalMimic");
				if (mimic == null)
				{
					mimic = CrystalStateActions.Find(position);
				}
				if (!liveEvent && mimic == null)
				{
					// A removed crystal has nothing to latch. If the host still has it,
					// the following layout rebuilds it with this checkpoint's latch.
					return true;
				}
				return ReplayState(position, kind, c => CrystalStateActions.ApplyCrystalMimic(c, playSound: liveEvent), () => mimic);
			case EntityEventKind.CrystalKineticLaunched:
				return ReplayState<CrystalBehaviour>(position, kind, CrystalStateActions.ApplyCrystalKinetic);
			case EntityEventKind.CrystalEMPActivated:
				return ReplayState<CrystalBehaviour>(position, kind, CrystalStateActions.ApplyCrystalEMP);
			case EntityEventKind.CrystalTeleportTriggered:
				// The teleported body already rides the 20 Hz player stream;
				// the replay is the same 2D observerlaugh + FlashBrief call the
				// trigger side made (CrystalTeleport.cs:27-28).
				return ReplayState<CrystalBehaviour>(position, kind, CrystalStateActions.ApplyCrystalTeleport);
			case EntityEventKind.GrabberGrabbed:
				// The grab's visuals are the player-side ragdoll/scream (each
				// side's own body); the tendril animation is Update-driven
				// everywhere — nothing to replay, the trace line is the record.
				// The fact needs no live-world entity, so it is applied.
				return true;
			default:
				_log.LogWarning("[TrapEvent] no replay action for {Kind}.", kind);
				return false;
		}
	}

	/// <summary>A state-family replay: run the shared action on the local entity
	/// at the position (the transition itself; the entity animates). Returns
	/// whether the row reached the live world, which is the restore account's
	/// currency — an entity the layer does not have is REFUSED, a copy that already
	/// carries the state is NOT (the state IS in the world), and a copy that cannot
	/// carry the fact at all is REFUSED; the decision itself is
	/// <see cref="TrapActionVerdict"/>, so the adapter only reports what it
	/// observed.</summary>
	private bool ReplayState<T>(Vector2 position, EntityEventKind kind, Func<T, TrapActionOutcome> action, Func<T?>? lookup = null) where T : Component
	{
		var entity = lookup is null ? TrapEffectApplier.FindTrap<T>(position, kind) : lookup();
		if (entity == null) // Unity object — ==
		{
			LogGoneWithNearest<T>(kind, position);
			return TrapActionVerdict.ReachedTheLiveWorld(null);
		}

		var outcome = action(entity);
		LogOutcome(kind, position, outcome);
		return TrapActionVerdict.ReachedTheLiveWorld(outcome);
	}

	/// <summary>One trace per verdict: the applied transition, the duplicate the
	/// local copy already carried, or the copy that cannot represent the fact (the
	/// divergence the restore report has to name instead of counting the row as
	/// restored). <paramref name="marker"/> is the shuttle door live relay's
	/// "(live)" tag — the trigger sound is part of that transition, and the elapsed
	/// branch of <see cref="ReplayShuttleDoor"/> names the late-joiner case in its
	/// own line.</summary>
	private void LogOutcome(EntityEventKind kind, Vector2 position, TrapActionOutcome outcome, string marker = "")
	{
		switch (outcome)
		{
			case TrapActionOutcome.Applied:
				_log.LogInformation("[TrapEvent] replayed {Kind} at {Pos}{Marker}.", kind, position, marker);
				break;
			case TrapActionOutcome.AlreadyInState:
				_log.LogDebug("[TrapEvent] {Kind} at {Pos} already consumed locally — duplicate dropped.", kind, position);
				break;
			default:
				_log.LogWarning("[TrapEvent] {Kind} at {Pos} cannot be represented on the local entity — the fact is NOT in the world.", kind, position);
				break;
		}
	}

	/// <summary>
	/// The shuttle door's replay — an ANIMATION-DRIVEN one-shot: activated +
	/// progress accumulate 2 s (pre-warning), then the doors lerp up over the
	/// next seconds and the script destroys itself at progress > 10. A late
	/// joiner must land at the CURRENT state: the snapshot's elapsed is the
	/// anchor — progress = elapsed puts the doors exactly where the host's are
	/// (elapsed > 10 → the doors sit at the top and the script destroys itself
	/// on the first Update, exactly like the host's already-gone door).
	/// A completed snapshot can arrive after the native controller retired.
	/// </summary>
	private bool ReplayShuttleDoor(Vector2 position, float elapsedSeconds, bool liveEvent)
	{
		var door = TrapEffectApplier.FindTrap<ShuttleStartOpen>(position);
		if (door == null) // Unity object — ==
		{
			if (ShuttleDoorReplayState.CompletedWithoutController(liveEvent, elapsedSeconds,
				Object.FindObjectsOfType<ShuttleStartOpen>(true).Length != 0))
			{
				_log.LogInformation("[TrapEvent] Shuttle door animation at {Pos} finished before replay ({Elapsed:F1} s).", position, elapsedSeconds);
				return true;
			}

			LogGoneWithNearest<ShuttleStartOpen>(EntityEventKind.ShuttleDoorOpened, position);
			return TrapActionVerdict.ReachedTheLiveWorld(null);
		}

		// Live relay (elapsed == 0): the trigger side just opened the door, so
		// this side must play the same collision-only trigger sound
		// (shuttleNotice) and let the door's own Update drive the animation and
		// the later shuttleOpen sound from the same start moment. This is the
		// path the earlier fix missed — the sound existed only in
		// TrapStateActions.ApplyShuttleDoor, which is the HOST executor, not the
		// guest replay.
		if (ShuttleDoorReplayState.ShouldReplayTriggerSound(elapsedSeconds))
		{
			var outcome = TrapStateActions.ApplyShuttleDoor(door);
			LogOutcome(EntityEventKind.ShuttleDoorOpened, position, outcome, marker: " (live)");
			return TrapActionVerdict.ReachedTheLiveWorld(outcome);
		}

		// Late-joiner snapshot: jump to the current elapsed point — no sounds
		// (the host's door is not re-playing its opening either).
		var state = ShuttleDoorReplayState.FromElapsed(elapsedSeconds);
		Traverse.Create(door).Field("activated").SetValue(true);
		Traverse.Create(door).Field("progress").SetValue(state.Progress);
		Traverse.Create(door).Field("playedSound").SetValue(state.PlayedSound);
		Traverse.Create(door).Field("didTalk").SetValue(state.DidTalk);

		_log.LogInformation("[TrapEvent] replayed ShuttleDoorOpened at {Pos} at elapsed {Elapsed:F1} s.", position, elapsedSeconds);
		return true;
	}

	/// <summary>
	/// A snapshot's position key found NO entity of the expected kind — the
	/// regenerated world has no such trap there (generation divergence: the
	/// trap layout is per-side random) or the entity is gone. Report the
	/// NEAREST same-kind entity's position — the divergence diagnostic (the
	/// fingerprinted blocks are identical; the entity layout is not covered by
	/// any fingerprint).
	/// </summary>
	private void LogGoneWithNearest<T>(EntityEventKind kind, Vector2 position) where T : Component
	{
		var nearest = Object.FindObjectsOfType<T>()
			.Select(t => (Trap: t, Distance: Vector2.Distance(t.transform.position, position)))
			.OrderBy(x => x.Distance)
			.FirstOrDefault();
		if (nearest.Trap != null) // Unity object — ==
		{
			_log.LogWarning("[TrapEvent] {Kind} at {Pos} has no entity — nearest {Type} at ({X:F1},{Y:F1}), {Dist:F1} away (generation divergence?).",
				kind, position, typeof(T).Name, nearest.Trap.transform.position.x, nearest.Trap.transform.position.y, nearest.Distance);
		}
		else if (EntityEventProfiles.IsPlacedHazard(kind))
		{
			_log.LogWarning("[TrapEvent] {Kind} at {Pos} has no entity of type {Type}.", kind, position, typeof(T).Name);
		}
		else
		{
			_log.LogInformation("[TrapEvent] {Kind} at {Pos} already gone — no {Type} anywhere.", kind, position, typeof(T).Name);
		}
	}

	/// <summary>
	/// The mine's explosion. Returns whether the row reached the live world: a
	/// duplicate (already exploded) IS applied — the world already carries the fact —
	/// and an ABSENT mine is applied too, because a mine that is not there cannot be
	/// armed, so its absence is the consumed state (a runtime-staged mine never
	/// returns in the regenerated layer). Live relays also play the explosion and
	/// apply its effect to nearby bodies.
	/// </summary>
	private bool ReplayMineExplosion(Vector2 position, bool liveEvent)
	{
		// A snapshot can consume the copy before the live presentation arrives.
		var mine = TrapEffectApplier.FindTrap<MineScript>(position);
		if (liveEvent)
		{
			ReplayExplosion(new ExplosionParams { position = position + Vector2.up, dismemberChance = 0.15f });
		}

		// Absent = consumed. A one-shot trap that the layer does not have cannot be
		// armed, so the fact is already true in the world (the 2026-11-17 reading: a
		// runtime-staged mine is not part of the regenerated layer, and refusing its
		// row failed a world that was correct).
		if (mine == null || !MineStateActions.MarkConsumed(mine)) // Unity object — ==
		{
			_log.LogInformation("[TrapEvent] mine at {Pos} is gone — the consumed state is satisfied.", position);
			return true;
		}

		// The host owns the drop roll, even if a member was first to press it.
		RemoteEntityDeath.Mark(mine.build, replayAnimalDeath: false);
		mine.build.health = 0f;

		_log.LogInformation("[TrapEvent] replayed mine explosion at {Pos}.", position);
		return true;
	}

	/// <summary>The turret self-destructed (on the host or another guest): replay
	/// the explosion with the turret's own parameters — pure-visual five-piece +
	/// real-body effect + remote-death consumption. The health &lt; 0.5 check is
	/// the consumption mark (already dead = a duplicate, dropped). Returns whether
	/// the row reached the live world — see <see cref="ReplayMineExplosion"/> for the
	/// counting rule.</summary>
	private bool ReplayTurretSelfDestructed(Vector2 position, bool liveEvent)
	{
		var turret = TrapEffectApplier.FindTrap<TurretScript>(position);
		var build = turret != null ? Traverse.Create(turret).Field("build").GetValue<BuildingEntity>() : null; // Unity object — ==
		if (build != null && build.health < 0.5f) // Unity object — ==
		{
			_log.LogDebug("[TrapEvent] turret at {Pos} already dead — duplicate dropped.", position);
			return true;
		}

		if (liveEvent)
		{
			ReplayExplosion(TrapEffectApplier.TurretExplosionParams(position));
		}

		if (turret == null) // Unity object — ==
		{
			_log.LogInformation("[TrapEvent] turret at {Pos} is gone — the self-destructed state is satisfied.", position);
			return true;
		}

		RemoteEntityDeath.Mark(build!, replayAnimalDeath: false);
		build!.health = 0f;
		var collider = turret.GetComponent<Collider2D>();
		if (collider != null) // Unity object — ==
		{
			collider.enabled = false;
		}

		_log.LogInformation("[TrapEvent] replayed turret self-destruct at {Pos}.", position);
		return true;
	}

	/// <summary>The unstable crystal exploded (on the host or another guest):
	/// replay the explosion with the crystal's own parameters — pure-visual
	/// five-piece + real-body effect + remote-death consumption. The health
	/// &lt; 0.5 check is the consumption mark (already dead = a duplicate, dropped);
	/// the 5 s pre-explosion ticking is a recorded gap (the trigger side's own
	/// experience — same as the mine's 0.8 s press visual). Returns whether the row
	/// reached the live world — see <see cref="ReplayMineExplosion"/> for the counting
	/// rule.</summary>
	private bool ReplayCrystalUnstableExplosion(Vector2 position, bool liveEvent, Vector2 blastPoint)
	{
		var crystal = CrystalStateActions.Find(position, "CrystalUnstable");
		if (crystal != null && crystal.build.health < 0.5f) // Unity object — ==
		{
			_log.LogDebug("[TrapEvent] unstable crystal at {Pos} already dead — duplicate dropped.", position);
			return true;
		}

		if (liveEvent)
		{
			var size = crystal != null ? crystal.crystalSize : 1f; // Unity object — ==
			ReplayExplosion(TrapEffectApplier.CrystalUnstableExplosionParams(blastPoint, size));
		}

		if (crystal == null) // Unity object — ==
		{
			_log.LogInformation("[TrapEvent] unstable crystal at {Pos} is gone — the consumed state is satisfied.", position);
			return true;
		}

		RemoteEntityDeath.Mark(crystal.build, replayAnimalDeath: false);
		crystal.build.health = 0f;

		_log.LogInformation("[TrapEvent] replayed unstable-crystal explosion at {Pos}.", position);
		return true;
	}

	/// <summary>
	/// Replay a plain player-item explosion (dynamite) on the receiving side:
	/// the pure-visual five-piece plus the real-body effect segment. Used by
	/// the dynamite event (DynamiteExplosionSync); the trap replays call the
	/// same two pieces through their own kind-specific consumption checks.
	/// </summary>
	internal void ReplayExplosion(ExplosionParams param)
	{
		ReplayExplosionVisual(param);
		ExplosionBodyEffect.ApplyToLocalBodies(param);
	}

	/// <summary>The pure-visual explosion five-piece (WorldGeneration.cs:3965-3970)
	/// — shared by the mine and turret replays.</summary>
	private void ReplayExplosionVisual(ExplosionParams param)
	{
		Sound.Play(param.sound, Vector2.zero, true, false, null, 1f, 1f, false, false);
		Object.Instantiate(Resources.Load("Special/ExplosionParticle"), param.position, Quaternion.identity);
		// The blastmark without a chunk parent (the game parents it to the
		// closest chunk, WorldGeneration.cs:3967-3969, which pulls the
		// Tilemap/GridLayout modules into the reference graph — a pure visual
		// difference, no state).
		var blastmark = Object.Instantiate(Resources.Load("Special/blastmark"), param.position, Quaternion.identity) as GameObject;
		if (blastmark != null) // Unity object — ==
		{
			blastmark.transform.eulerAngles = new Vector3(0f, 0f, Random.value * 360f);
		}

		PlayerCamera.main.shaker.Shake(param.range * 20f);
	}
}
