using System;
using System.Collections;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Shared state-family actions for the lifepod/unlock entities — the SAME
/// application runs on the host (TrapEffectApplier) and on the replaying
/// guests (TrapVisualReplay): find the entity at the event position, apply the
/// transition, the entity's own Update/animation drives the rest. Each action
/// mirrors the game's own code path for the transition (the trigger side ran
/// the original) and returns <see cref="TrapActionOutcome"/>: APPLIED when it
/// wrote the transition, ALREADY IN STATE when the local copy had consumed the
/// one-shot transition (a duplicate event — the two-trigger race: two guests
/// trip the same mine/shower/terminal almost simultaneously; both report, both
/// receive the other's relay; the receiver must DROP what it already did
/// locally, never re-apply it), and NOT APPLICABLE when this copy cannot carry
/// the fact at all (the divergence case — a restore must not count such a row as
/// reached; see <see cref="TrapActionVerdict"/>). The caller logs the drop
/// (留痕 — a duplicate that reaches the apply step is evidence).
/// </summary>
internal static class TrapStateActions
{
	private static readonly AccessTools.FieldRef<SpikeStabberScript, bool> SpikeActivated =
		AccessTools.FieldRefAccess<SpikeStabberScript, bool>("activated");

	internal static bool IsSpikeSpent(SpikeStabberScript spike) => SpikeActivated(spike);

	internal static TrapActionOutcome RestoreSpentSpike(SpikeStabberScript spike)
	{
		if (IsSpikeSpent(spike))
		{
			return TrapActionOutcome.AlreadyInState;
		}

		SpikeActivated(spike) = true;
		spike.GetComponent<Animator>().Play("SpikeStab", -1, 1f);
		spike.GetComponent<BuildingEntity>().description = Locale.GetBuilding("spikestabberdscused");
		return TrapActionOutcome.Applied;
	}
	/// <summary>Shuttle door: activate + replay the TRIGGER sound (shuttleNotice,
	/// ShuttleStartOpen.cs:53 — the collision-only sound the peers never hear),
	/// then the entity's own Update drives the door animation and the moving
	/// sound (shuttleOpen at 2 s, ShuttleStartOpen.cs:26-30) from the same start
	/// moment on both sides. The 50 % talk is the trigger-side player's local
	/// UI, not replayed.</summary>
	internal static TrapActionOutcome ApplyShuttleDoor(ShuttleStartOpen door)
	{
		if (Traverse.Create(door).Field("activated").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		Traverse.Create(door).Field("activated").SetValue(true);
		Sound.Play("shuttleNotice", door.transform.position, false, false, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Heat button: toggle the controller's heat state until it matches
	/// the trigger side's (ToggleHeatState cycles 0→1→2→0 and writes heater/
	/// desiredTemp/enabled/sprite/description — the game's own write path).
	/// Repeatable — every toggle applies. A target the cycle cannot reach (the
	/// trigger side sends 0..2, so this is a corrupt or foreign Extra) leaves the
	/// controller on a state the row does not name: that is NOT APPLICABLE, never
	/// an applied row — `LifepodHeatChanged` is durable projectable state, so the
	/// restore account reads this answer.
	///
	/// The row carries the heat state the toggle REACHED, so a copy with no heater
	/// cannot represent a state it does not already hold: every step of the cycle writes
	/// `heater.desiredTemp` / `heater.enabled` (LifepodController.cs:25-26/33-34/39),
	/// and `heater` is one of the two inspector members the controller's own Start
	/// never touches (it writes heatSprite, disinfectSprite and heatButton,
	/// LifepodController.cs:8-13) — nothing else in the game's lifecycle would have
	/// noticed its absence. The state the row names is checked FIRST, though: a copy
	/// already AT the row's state is APPLIED with no heater needed (the heater is only
	/// the way to REACH a state), and only a copy that would have to toggle refuses.
	/// That refusal is what keeps the unguarded game call out of the restore path: the
	/// exception would escape the replay's row loop, discard the rest of the entity
	/// half's rows and report that whole half as not written (before the half-scoped
	/// containment it discarded the live-world half's account and every handover).</summary>
	internal static TrapActionOutcome ApplyHeat(LifepodController controller, byte target)
	{
		if (controller.heatState == target)
		{
			return TrapActionOutcome.Applied; // already at the row's state — nothing to toggle (a duplicate, or a no-op)
		}

		if (controller.heater == null) // Unity object — ==
		{
			return TrapActionOutcome.NotApplicable; // no heater on this copy: the state cannot be REACHED here
		}

		var guard = 0;
		while (controller.heatState != target && guard++ < 4)
		{
			controller.ToggleHeatState();
		}

		return controller.heatState == target
			? TrapActionOutcome.Applied
			: TrapActionOutcome.NotApplicable; // the requested heat state is not representable here
	}

	/// <summary>Replay the spent button, particles and sound, never the native three-second
	/// treatment loop: LifepodShower.Update treats PlayerCamera.main.body on every machine.
	///
	/// The row names the shower ACTIVATION, so a copy whose prefab carries no
	/// shower cannot carry the fact: `ActivateShower` dereferences `this.shower`
	/// unconditionally (LifepodController.cs:45-49), and `shower` is an inspector
	/// member the controller's own Start never touches — the same silent absence as
	/// the heater. NOT APPLICABLE keeps that unguarded game call out of the restore
	/// path, where its exception would escape the replay's row loop, discard the rest
	/// of the entity half's rows and report that half as not written (before the
	/// half-scoped containment it discarded the live-world half's account and every
	/// handover): one row's divergence must not cost the rows behind it.</summary>
	internal static TrapActionOutcome ApplyShower(LifepodController controller)
	{
		var shower = controller.shower;
		if (shower == null) // Unity object — ==
		{
			return TrapActionOutcome.NotApplicable; // no shower on this copy: the activation exists nowhere
		}

		return ReplayShowerActivation(shower.activated,
			() => shower.enabled = false,
			controller.ActivateShower);
	}

	internal static TrapActionOutcome ReplayShowerActivation(bool alreadyActivated, Action disableNativeUpdate, Action activate)
	{
		if (alreadyActivated)
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		disableNativeUpdate();
		activate();
		return TrapActionOutcome.Applied;
	}

	/// <summary>Blood terminal unlocked: Backgroundify the terminal and every
	/// reinforceddoor in a 6 m radius (BioTerminalScript.cs:33-43, minus the
	/// blood consumption — that already happened on the trigger side). The
	/// terminal's disabled collider is the consumption mark.
	///
	/// The trigger patch reports the collider's enabled → disabled transition
	/// (TrapBioTerminalPatch.cs:21-32), so the Backgroundify IS the fact this row
	/// carries: a copy that has no BuildingEntity to backgroundify cannot carry it
	/// at all, and the unlock is REFUSED rather than answered APPLIED off the sound
	/// alone. The refusal writes nothing — the beep and the neighbouring doors are
	/// parts of the same unlock, and half of it would leave the terminal
	/// interactive while the account calls the row restored.</summary>
	internal static TrapActionOutcome ApplyBioTerminal(BioTerminalScript terminal)
	{
		var building = terminal.GetComponent<BuildingEntity>(); // the private field's value (BioTerminalScript.Start)
		if (building == null) // Unity object — ==
		{
			return TrapActionOutcome.NotApplicable; // no building to backgroundify: the unlock exists nowhere
		}

		var collider = building.GetComponent<Collider2D>();
		if (collider != null && !collider.enabled) // Unity object — ==
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		building.Backgroundify();
		Sound.Play("beep", terminal.transform.position, false, true, null, 1f, 1f, false, false);
		BackgroundifyNearbyDoors(terminal.transform.position, 6f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Only ScrapEaterScript.Update rounds for display. Restore the door silently even before Start.</summary>
	internal static void ApplyScrapEater(ScrapEaterScript eater, float amount, bool liveEvent)
	{
		var wasLocked = eater.scrapAmount < ScrapEaterScript.target;
		eater.scrapAmount = amount;
		if (amount < ScrapEaterScript.target)
		{
			return;
		}

		eater.GetComponent<BuildingEntity>().Backgroundify();
		BackgroundifyNearbyDoors(eater.transform.position, 2f);
		if (liveEvent && wasLocked)
		{
			Sound.Play("beep", eater.transform.position, false, true, null, 1f, 1f, false, false);
		}
	}

	/// <summary>Apply only the spent appearance and live sound. The contact winner owns the treatment.</summary>
	internal static TrapActionOutcome ApplyMedStation(MedStationScript station, bool liveEvent) =>
		ConsumeMedStation(station, liveEvent, BackgroundifyMedStation, PlayMedStationEffects);

	private static TrapActionOutcome ConsumeMedStation(MedStationScript station, bool liveEvent,
		Action<MedStationScript> backgroundify, Action<MedStationScript> playEffects)
	{
		var didHeal = Traverse.Create(station).Field("didHeal");
		if (didHeal.GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState;
		}

		didHeal.SetValue(true);
		backgroundify(station);
		if (liveEvent)
		{
			playEffects(station);
		}

		return TrapActionOutcome.Applied;
	}

	private static void BackgroundifyMedStation(MedStationScript station)
	{
		// Layout replay can instantiate the station before MedStationScript.Start caches build.
		var building = station.GetComponent<BuildingEntity>();
		if (building != null) // Unity object — ==
		{
			building.Backgroundify();
		}
	}

	private static void PlayMedStationEffects(MedStationScript station) =>
		Sound.Play("medicalstation", station.transform.position, false, true, null, 1f, 1f, false, false);

	/// <summary>Restore the consumed gift silently. Only a live committed move plays sound.</summary>
	internal static TrapActionOutcome ApplyBattery(BatteryRecharger recharger)
	{
		if (!Traverse.Create(recharger).Field("firstTime").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		Traverse.Create(recharger).Field("firstTime").SetValue(false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Spikestabber: run the one-shot Stab() — the game's own anim/sound/
	/// activated; the CheckStab frame callback then hurts the local real bodies
	/// above, exactly like the trigger side.</summary>
	internal static TrapActionOutcome ApplySpike(SpikeStabberScript spike)
	{
		if (IsSpikeSpent(spike))
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		spike.Stab();
		return TrapActionOutcome.Applied;
	}

	/// <summary>Stalactite: run the one-shot Drop() — the spike falls; its
	/// DamagingCrate hurts whatever it lands on (the local real bodies).</summary>
	internal static TrapActionOutcome ApplyStalactite(StalactiteDropper dropper)
	{
		if (Traverse.Create(dropper).Field("dropped").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		dropper.Drop();
		return TrapActionOutcome.Applied;
	}

	/// <summary>Geyser (repeatable — the game's OWN cooldown gate is the check:
	/// TryRumble returns while rumbling or within 10 s of an activation, so a
	/// duplicate event is dropped by the game's state machine). The event
	/// arrives at the RUMBLE START (the report rides the true event start,
	/// 2026-08-10): re-running TryRumble replays the 1 s forewarning (sound +
	/// shake) in sync with the trigger side, and both sides' Updates erupt
	/// together — this is the sync, not a re-rumble. The liquid type is NOT
	/// part of the event: it was bound at generation time by the host
	/// (GeyserStateSnapshot, #128) — the spout just runs.</summary>
	internal static TrapActionOutcome ApplyGeyser(GeyserScript geyser)
	{
		geyser.TryRumble();
		return TrapActionOutcome.Applied;
	}

	internal static void PlayKeypadTone(Vector2 position, byte tone)
	{
		if (tone > 9)
		{
			return;
		}

		var keypad = TrapEffectApplier.FindTrap<Openable>(position);
		if (keypad != null && keypad.isKeypad && ((Vector2)keypad.transform.position - position).sqrMagnitude < 0.25f)
		{
			Sound.Play("beep" + (char)('0' + tone), keypad.transform.position, false, false, null, 1f, 1f, true);
		}
	}

	// The native owner alone resolves obstruction, water, personal hit sounds and hearing loss.
	internal static TrapActionOutcome ApplySoundCannon(SoundCannon cannon)
	{
		if (Traverse.Create(cannon).Field("spent").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		// Native Update gates acquisition on !spent, but finishes an active
		// local charge independently. A peer's earlier shot must not cancel it.
		Traverse.Create(cannon).Field("spent").SetValue(true);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Cave-tick nest: consume the one-shot started — stop the particles
	/// and kill the nest (the 16 spiders ride the EntitySpawned channel + runtime
	/// enemy binding).</summary>
	internal static TrapActionOutcome ApplyCaveTicks(CaveTickSpawner nest) => ApplyCaveTicks(nest, live: true);

	internal static TrapActionOutcome ApplyCaveTicks(CaveTickSpawner nest, bool live)
	{
		if (Traverse.Create(nest).Field("started").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		Traverse.Create(nest).Field("started").SetValue(true);
		var particles = nest.GetComponent<ParticleSystem>();
		if (particles != null) // Unity object — ==
		{
			particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
		}

		if (live)
		{
			Object.Destroy(nest.gameObject, 10f);
			Sound.Play("caveticks", Vector2.zero, true, false, null, 0.7f, 1f, false, false);
		}
		else
		{
			nest.gameObject.SetActive(false);
			Object.Destroy(nest.gameObject);
		}
		return TrapActionOutcome.Applied;
	}

	/// <summary>Clamping consumes the teeth. Only the triggering player's
	/// native limb takes damage; release never restores the trigger.</summary>
	internal static TrapActionOutcome ApplyBearTrapClamped(BearTrap trap) => ApplyBearTrapClamped(trap, live: true);

	// A layout repair can close a new instance before Start captures its open sprite.
	private static readonly ConditionalWeakTable<BearTrap, Sprite> OpenSprites = new();

	internal static TrapActionOutcome ApplyBearTrapClamped(BearTrap trap, bool live)
	{
		if (Traverse.Create(trap).Field("activated").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already clamped — a duplicate event
		}

		Traverse.Create(trap).Field("activated").SetValue(true);
		if (live)
		{
			Sound.Play("beartrap", trap.transform.position, false, false, null, 1f, 1f, false, false);
			PlayerCamera.main.shaker.Shake(50f);
		}
		var sprite = trap.GetComponent<SpriteRenderer>();
		if (sprite.sprite != null)
		{
			OpenSprites.GetValue(trap, _ => sprite.sprite);
		}
		sprite.sprite = trap.closeSprite;
		if (trap.transform.childCount > 0)
		{
			Object.Destroy(trap.transform.GetChild(0).gameObject);
		}

		return TrapActionOutcome.Applied;
	}

	/// <summary>Beartrap RELEASED (the caught body stood up on the trigger side):
	/// restore the visual and unlatch sound without rearming the spent trap.</summary>
	internal static TrapActionOutcome ApplyBearTrapReleased(BearTrap trap) => ApplyBearTrapReleased(trap, live: true);

	internal static TrapActionOutcome ApplyBearTrapReleased(BearTrap trap, bool live)
	{
		var activated = Traverse.Create(trap).Field("activated");
		var sprite = trap.GetComponent<SpriteRenderer>();
		var orig = OpenSprites.TryGetValue(trap, out var open) ? open : Traverse.Create(trap).Field("origSprite").GetValue<Sprite>();
		if (trap.caughtLimb != null || (activated.GetValue<bool>() && sprite.sprite == orig))
		{
			return TrapActionOutcome.AlreadyInState; // locally caught limbs are released by BearTrap.Update
		}

		// A snapshot can arrive after the clamp. The native release restores
		// the open sprite, not the trigger or the child consumed on first use.
		if (!activated.GetValue<bool>() && trap.transform.childCount > 0)
		{
			Object.Destroy(trap.transform.GetChild(0).gameObject);
		}

		activated.SetValue(true);
		if (live && sprite.sprite == trap.closeSprite)
		{
			Sound.Play("beartrapunlatch", trap.transform.position, false, true, null, 1f, 1f, false, false);
		}

		if (orig != null) // Unity object — ==
		{
			sprite.sprite = orig;
		}

		return TrapActionOutcome.Applied;
	}

	// Native updates own the countdown and rearming on each copy.
	private static readonly AccessTools.FieldRef<BarbedFence, float> FenceCooldown =
		AccessTools.FieldRefAccess<BarbedFence, float>("soundPlayCooldown");
	private static readonly AccessTools.FieldRef<JumpPadScript, float> JumpPadCooldown =
		AccessTools.FieldRefAccess<JumpPadScript, float>("cooldown");

	internal static bool FenceReady(BarbedFence fence) => FenceCooldown(fence) <= 0f;
	internal static bool JumpPadReady(JumpPadScript pad) => JumpPadCooldown(pad) <= 0f;

	/// <summary>Barbed fence hit: hitSprite + fence sound.</summary>
	internal static TrapActionOutcome ApplyBarbedFence(BarbedFence fence)
	{
		if (!FenceReady(fence))
		{
			return TrapActionOutcome.AlreadyInState;
		}

		FenceCooldown(fence) = 10f;
		fence.GetComponent<SpriteRenderer>().sprite = fence.hitSprite;
		Sound.Play("fence", fence.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Coil shock: zap + light flash (the intensity decays back on its
	/// own) + shake.</summary>
	internal static TrapActionOutcome ApplyCoil(CoilScript coil)
	{
		if (coil.cooldown > 0f)
		{
			return TrapActionOutcome.AlreadyInState;
		}

		coil.cooldown = 30f;
		CoilCooldown.StartFor(coil);
		if (coil.part != null) // Unity object
		{
			coil.part.Stop();
		}

		SetLightIntensity(coil, 1f);
		Sound.Play("zap", coil.transform.position, false, true, null, 1f, 1f, false, false);
		PlayerCamera.main.shaker.Shake(200f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Replay the gore sound. Building damage travels separately.</summary>
	internal static TrapActionOutcome ApplyCactus(CactusScript cactus)
	{
		Sound.Play($"gore{Random.Range(1, 6)}", cactus.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Both launches flash and play the sound. Only a limb launch shakes the camera.</summary>
	internal static TrapActionOutcome ApplyJumpPad(JumpPadScript pad, bool limb)
	{
		if (!JumpPadReady(pad))
		{
			return TrapActionOutcome.AlreadyInState;
		}

		JumpPadCooldown(pad) = 15f;
		SetLightIntensity(pad, 1f);
		Sound.Play("jumppad", pad.transform.position, false, true, null, 1f, 1f, false, false);
		if (limb)
		{
			PlayerCamera.main.shaker.Shake(70f);
		}
		return TrapActionOutcome.Applied;
	}

	/// <summary>Banana slip: the plantslip sound.</summary>
	internal static TrapActionOutcome ApplyBananaSlip(BananaPlantSlip plant)
	{
		Sound.Play("plantslip", plant.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	internal static AudioSource? PlayTurretCue(string clip, Vector2 origin, float volume = 1f)
	{
		var camera = PlayerCamera.main;
		if (camera == null || camera.body == null)
		{
			return null;
		}

		var gain = TurretReplayTimeline.VolumeAt(Vector2.Distance(origin, camera.body.transform.position));
		return gain > 0f ? Sound.Play(clip, origin, true, false, null, volume * gain) : null;
	}

	private static readonly AccessTools.FieldRef<GunmineScript, bool> GunMineReloaded =
		AccessTools.FieldRefAccess<GunmineScript, bool>("didReload");

	internal static TrapActionOutcome ApplyGunMine(GunmineScript mine)
	{
		if (mine.cooldown > 0f)
		{
			return TrapActionOutcome.AlreadyInState;
		}

		// Only the camera that saw the contact fires the damaging ray. Leave the native
		// reload clock stopped as long as the sensor is occupied.
		mine.cooldown = 6f;
		GunMineReloaded(mine) = false;
		PlayTurretCue("rifleshot", mine.transform.position);
		var particles = mine.GetComponentInChildren<ParticleSystem>();
		if (particles != null)
		{
			particles.Play();
		}
		return TrapActionOutcome.Applied;
	}

	internal static TrapActionOutcome ApplyTurretFired(TurretScript turret, byte extra)
	{
		// This client may have acquired the target independently before the relay arrived.
		if (turret.didBeep)
		{
			return TrapActionOutcome.AlreadyInState;
		}

		var timeline = TurretReplayTimeline.OnWarning(extra);
		PlayTurretCue("turretsee", turret.transform.position);
		Traverse.Create(turret).Property("timeSinceFired").SetValue(timeline.TimeSinceFired);
		Traverse.Create(turret).Field("didShoot").SetValue(timeline.DidShoot);
		Traverse.Create(turret).Field("didBeep").SetValue(timeline.DidBeep);
		TurretLightSpriteGate.Begin(turret, timeline.ShotDelay);
		turret.StartCoroutine(DelayedFireVisuals(turret, timeline.ShotDelay));
		return TrapActionOutcome.Applied;
	}

	private static IEnumerator DelayedFireVisuals(TurretScript turret, float delay)
	{
		yield return new WaitForSeconds(delay);
		if (turret == null) // Unity object — ==
		{
			yield break; // destroyed while the delay ran
		}

		Traverse.Create(turret).Property("timeSinceFired").SetValue(TurretReplayTimeline.FiringTimeSinceFired); // the firing moment: fire skin + lamp + shot visuals together
		PlayTurretCue("rifleshot", turret.barrel.position);
		var particles = turret.GetComponentInChildren<ParticleSystem>();
		if (particles != null) // Unity object — ==
		{
			particles.Play();
		}

		var tracer = Object.Instantiate(Resources.Load("Special/TurretLine"), Vector2.zero, Quaternion.identity) as GameObject;
		if (tracer != null) // Unity object — ==
		{
			var line = tracer.GetComponent<LineRenderer>();
			var pos = turret.barrel != null ? (Vector2)turret.barrel.position : (Vector2)turret.transform.position; // Unity object — ==
			var end = pos + (Vector2)(turret.transform.right * turret.transform.localScale.x) * TurretReplayTimeline.RayLength;
			line.SetPosition(0, pos);
			line.SetPosition(1, end);
			Object.Destroy(tracer, 0.05f);
		}
	}

	/// <summary>Write the private Light2D field's intensity through reflection
	/// (the Light2D type lives in the URP assembly — not in the reference graph;
	/// the game's own Update decays the intensity back).</summary>
	private static void SetLightIntensity(Component owner, float intensity)
	{
		var light = Traverse.Create(owner).Field("light").GetValue();
		if (light == null)
		{
			return;
		}

		Traverse.Create(light).Property("intensity").SetValue(intensity);
	}

	/// <summary>Backgroundify every reinforceddoor near a position (shared by the
	/// bio terminal and the scrap eater unlocks).</summary>
	private static void BackgroundifyNearbyDoors(Vector2 position, float radius)
	{
		foreach (var collider in Physics2D.OverlapCircleAll(position, radius))
		{
			if (collider.TryGetComponent<BuildingEntity>(out var entity) && entity.id == "reinforceddoor")
			{
				entity.Backgroundify();
			}
		}
	}
}
