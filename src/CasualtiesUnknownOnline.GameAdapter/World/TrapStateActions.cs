using System;
using System.Collections;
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

	/// <summary>Shower button: activate (ActivateShower → shower.Activate + the
	/// disinfect sprite; the shower's own Update cleanses the local real body
	/// for 3 s). The shower's activated flag is the consumption mark.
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
		if (controller.shower == null) // Unity object — ==
		{
			return TrapActionOutcome.NotApplicable; // no shower on this copy: the activation exists nowhere
		}

		if (controller.shower.activated)
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		controller.ActivateShower();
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

	/// <summary>Scrap eater fed: write the progress (the Update writes the
	/// description from scrapAmount every frame); at 100 % run the unlock
	/// (Backgroundify + the 2 m doors + beep — ScrapEaterScript.cs:27-39).
	/// A PROGRESS event always applies (every feed reports the new gauge);
	/// the unlock part is idempotent (Backgroundify re-runs are no-ops).
	///
	/// The gauge IS the fact this row carries — the trigger patch reports every
	/// successful feed with the progress it reached (TrapScrapEaterPatch.cs:21-27),
	/// and the kernel row is overwritten by the next feed — and `scrapAmount` is a
	/// plain field this action always writes, so the verdict stays APPLIED when the
	/// entity's own building is missing: the 100 % unlock is a CONSEQUENCE of the
	/// gauge, and a null `build` would already be throwing in the game's own
	/// ScrapEaterScript.Update (ScrapEaterScript.cs:16) on that copy. (The bio
	/// terminal's row is the opposite case: its patch reports the unlock itself, so
	/// there the missing building refuses the row.)</summary>
	internal static TrapActionOutcome ApplyScrapEater(ScrapEaterScript eater, byte progress)
	{
		eater.scrapAmount = progress / 100f * ScrapEaterScript.target;
		if (progress < 100)
		{
			return TrapActionOutcome.Applied;
		}

		if (eater.build != null) // Unity object — ==
		{
			eater.build.Backgroundify();
		}

		Sound.Play("beep", eater.transform.position, false, true, null, 1f, 1f, false, false);
		BackgroundifyNearbyDoors(eater.transform.position, 2f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>TrapMedStationPatch reports the didHeal latch. A checkpoint restores
	/// the spent station, not a new trigger for whoever happens to stand there.</summary>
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

	private static void PlayMedStationEffects(MedStationScript station)
	{
		Sound.Play("medicalstation", station.transform.position, false, true, null, 1f, 1f, false, false);
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
		if (body != null && Vector2.Distance(station.transform.position, body.transform.position) < 2.5f)
		{
			station.StartCoroutine(HealAnimation(station, body));
		}
	}

	/// <summary>Battery charger used: consume the firstTime mp3 gift and replay
	/// the insert sound (the insert itself rides the item domain — the battery
	/// IS a world item, its position/condition sync there; only the one-shot
	/// gift and the sound need the event).</summary>
	internal static TrapActionOutcome ApplyBattery(BatteryRecharger recharger)
	{
		if (!Traverse.Create(recharger).Field("firstTime").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		Traverse.Create(recharger).Field("firstTime").SetValue(false);
		Sound.Play("batteryinsert", recharger.transform.position, false, true, null, 1f, 1f, false, false);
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

	/// <summary>Mine pressed: the transient 0.8 s pre-explosion visual —
	/// pressedSprite + the native "mine" sound (MineScript.cs:44-51). The
	/// game's private `pressed` latch is deliberately NOT written: setting it
	/// would make the local MineScript.Update count down and explode the mine
	/// naturally, double-applying the world effects that the MineExploded event
	/// already replays. The MinePressReplayMarker owns the duplicate guard for
	/// this transient event (a second guest's report of the same press must not
	/// replay the sprite/sound again).</summary>
	internal static TrapActionOutcome ApplyMinePressed(MineScript mine)
	{
		if (Traverse.Create(mine).Field("pressed").GetValue<bool>()
			|| Traverse.Create(mine).Field("exploded").GetValue<bool>()
			|| mine.GetComponent<MinePressReplayMarker>() != null) // Unity object — ==
		{
			return TrapActionOutcome.AlreadyInState; // already triggered/consumed/replayed — a duplicate
		}

		mine.GetComponent<SpriteRenderer>().sprite = mine.pressedSprite;
		Sound.Play("mine", mine.transform.position, false, true, null, 1f, 1f, false, false);
		mine.gameObject.AddComponent<MinePressReplayMarker>();
		return TrapActionOutcome.Applied;
	}

	/// <summary>Sound cannon: consume the one-shot spent + cancel the charge,
	/// and replay the blast sound — sonarouch is a 2D GLOBAL sound
	/// (SoundCannon.cs:64), so the peers hear the blast at any distance. The
	/// blast DAMAGE is not replayed: it is the trigger-side player's
	/// single-target effect and rides the CharacterData report. The deafening
	/// UI (hearing loss etc.) happened on the triggering side.</summary>
	internal static TrapActionOutcome ApplySoundCannon(SoundCannon cannon)
	{
		if (Traverse.Create(cannon).Field("spent").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		Traverse.Create(cannon).Field("spent").SetValue(true);
		Traverse.Create(cannon).Field("charging").SetValue(false);
		Sound.Play("sonarouch", cannon.transform.position, true, false, null, 1f, 1f, false, true);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Cave-tick nest: consume the one-shot started — stop the particles
	/// and kill the nest (the 16 spiders ride the EntitySpawned channel + runtime
	/// enemy binding).</summary>
	internal static TrapActionOutcome ApplyCaveTicks(CaveTickSpawner nest)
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

		Object.Destroy(nest.gameObject, 10f);
		Sound.Play("caveticks", Vector2.zero, true, false, null, 0.7f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Beartrap CLAMPED (repeatable — the activated flag is the current-
	/// clamp mark, cleared on release): close the visual (closeSprite + sound +
	/// shake + the child teeth). The clamp's limb damage happened on the
	/// triggering side (its OWN limb is clamped); the peers see the closed trap.</summary>
	internal static TrapActionOutcome ApplyBearTrapClamped(BearTrap trap)
	{
		if (Traverse.Create(trap).Field("activated").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already clamped — a duplicate event
		}

		Traverse.Create(trap).Field("activated").SetValue(true);
		Sound.Play("beartrap", trap.transform.position, false, false, null, 1f, 1f, false, false);
		trap.GetComponent<SpriteRenderer>().sprite = trap.closeSprite;
		if (trap.transform.childCount > 0)
		{
			Object.Destroy(trap.transform.GetChild(0).gameObject);
		}

		PlayerCamera.main.shaker.Shake(50f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Beartrap RELEASED (the caught body stood up on the trigger side):
	/// restore the visual (origSprite + unlatch sound).</summary>
	internal static TrapActionOutcome ApplyBearTrapReleased(BearTrap trap)
	{
		if (!Traverse.Create(trap).Field("activated").GetValue<bool>())
		{
			return TrapActionOutcome.AlreadyInState; // already open — a duplicate event
		}

		Traverse.Create(trap).Field("activated").SetValue(false);
		Sound.Play("beartrapunlatch", trap.transform.position, false, true, null, 1f, 1f, false, false);
		var orig = Traverse.Create(trap).Field("origSprite").GetValue<Sprite>();
		if (orig != null) // Unity object — ==
		{
			trap.GetComponent<SpriteRenderer>().sprite = orig;
		}

		return TrapActionOutcome.Applied;
	}

	// ---- Visual family (repeatable — the game's own cooldown gates are the
	// checks; a duplicate application is a harmless re-sound/re-sprite) ----

	/// <summary>Barbed fence hit: hitSprite + fence sound.</summary>
	internal static TrapActionOutcome ApplyBarbedFence(BarbedFence fence)
	{
		fence.GetComponent<SpriteRenderer>().sprite = fence.hitSprite;
		Sound.Play("fence", fence.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Coil shock: zap + light flash (the intensity decays back on its
	/// own) + shake.</summary>
	internal static TrapActionOutcome ApplyCoil(CoilScript coil)
	{
		SetLightIntensity(coil, 1f);
		Sound.Play("zap", coil.transform.position, false, true, null, 1f, 1f, false, false);
		PlayerCamera.main.shaker.Shake(200f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Cactus hit: the gore sound (the cactus's own self-damage stays
	/// local, a recorded small divergence).</summary>
	internal static TrapActionOutcome ApplyCactus(CactusScript cactus)
	{
		Sound.Play($"gore{Random.Range(1, 6)}", cactus.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Jump pad launch: light flash + jumppad sound + shake.</summary>
	internal static TrapActionOutcome ApplyJumpPad(JumpPadScript pad)
	{
		SetLightIntensity(pad, 1f);
		Sound.Play("jumppad", pad.transform.position, false, true, null, 1f, 1f, false, false);
		PlayerCamera.main.shaker.Shake(70f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Banana slip: the plantslip sound.</summary>
	internal static TrapActionOutcome ApplyBananaSlip(BananaPlantSlip plant)
	{
		Sound.Play("plantslip", plant.transform.position, false, true, null, 1f, 1f, false, false);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Turret fired: the rifleshot sound, then consume the fire state on
	/// the peer's copy — timeSinceFired = 0 + didShoot = true start its 15 s
	/// reload (TurretScript.cs:30-53), so a peer walking into range gets beeped
	/// but NOT shot during the reload, matching the triggering side. The tracer
	/// beam and the lightSprite flicker are both replayed at the firing moment
	/// (the latter via TurretLightSpriteGate).</summary>
	internal static TrapActionOutcome ApplyTurretFired(TurretScript turret)
	{
		// The timeline decision (warning → 3 s / firing → 0 s / 15 s reload) is
		// the pure TurretReplayTimeline — the #131 timing fix, locked by tests;
		// this method only binds it to the game fields and plays the sounds.
		// At t = 0 the warning (turretsee, TurretScript.cs:69 — 2D) — the
		// trigger side's discovery moment; the post-fire STATE is set
		// immediately (didShoot starts the 15 s reload, didBeep pins the
		// discovery branch off — the 0.5 s window is silent like single-player
		// and the game's own Update can never fire a REAL shot, the `!didShoot`
		// guard). timeSinceFired = 3 s at the warning keeps the fire skin/lamp
		// dark until the 0.5 s coroutine sets 0 at the firing moment.
		var timeline = TurretReplayTimeline.OnWarning();
		Sound.Play("turretsee", turret.transform.position, true, false, null, 1f, 1f, false, false);
		Traverse.Create(turret).Property("timeSinceFired").SetValue(timeline.TimeSinceFired);
		Traverse.Create(turret).Field("didShoot").SetValue(timeline.DidShoot);
		Traverse.Create(turret).Field("didBeep").SetValue(timeline.DidBeep);
		TurretLightSpriteGate.Begin(turret); // keep lightSprite steady until the shot — TurretScript.cs:29 would otherwise flicker it 0.5 s early
		turret.StartCoroutine(DelayedFireVisuals(turret));
		return TrapActionOutcome.Applied;
	}

	/// <summary>The shot visual 0.5 s after the warning — the trigger side's
	/// beepTime firing moment (TurretScript.cs:40). Pure visual (no Shoot() —
	/// the shot's damage is the trigger-side player's single-target effect).
	/// timeSinceFired = 0 lands HERE, at the firing moment — the fireSprite
	/// skin and the fireLamp are driven by it (TurretScript.cs:26-28) and must
	/// light when the trigger side's shot does, not at the warning.</summary>
	private static IEnumerator DelayedFireVisuals(TurretScript turret)
	{
		yield return new WaitForSeconds(TurretReplayTimeline.ShotDelaySeconds);
		if (turret == null) // Unity object — ==
		{
			yield break; // destroyed while the delay ran
		}

		Traverse.Create(turret).Property("timeSinceFired").SetValue(TurretReplayTimeline.FiringTimeSinceFired); // the firing moment: fire skin + lamp + shot visuals together
		Sound.Play("rifleshot", turret.transform.position, true, false, null, 1f, 1f, false, false);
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
			var end = pos + (Vector2)(turret.transform.right * turret.transform.localScale.x) * 200f;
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

	/// <summary>The med station's laser-heal coroutine, copied from
	/// MedStationScript.HealBody (MedStationScript.cs:32-61 — Copy source:
	/// Assembly-CSharp, reverse-engineering 2026-08-10).</summary>
	private static IEnumerator HealAnimation(MedStationScript station, Body body)
	{
		var line = station.GetComponent<LineRenderer>();
		var time = 0f;
		if (line != null) // Unity object — ==
		{
			line.enabled = true;
		}

		while (time < 3f)
		{
			time += Time.deltaTime;
			if (line != null)
			{
				line.SetPosition(0, station.transform.position);
				line.SetPosition(1, body.limbs[1].transform.position);
			}

			yield return null;
		}

		body.hunger = Mathf.Max(body.hunger, Mathf.Lerp(body.hunger, 100f, 0.5f));
		body.thirst = Mathf.Max(body.thirst, Mathf.Lerp(body.thirst, 100f, 0.5f));
		body.GetComponent<Painkillers>()?.opiateAmount += 30f;
		body.happiness += 4f;
		body.sicknessAmount *= 0.5f;
		body.stamina += 50f;
		body.energy += 30f;
		foreach (var limb in body.limbs)
		{
			limb.bleedAmount *= 0.5f;
			limb.muscleHealth = Mathf.Lerp(limb.muscleHealth, 100f, 0.3f);
			limb.skinHealth = Mathf.Lerp(limb.skinHealth, 100f, 0.3f);
			limb.boneHealTimer *= 0.5f;
			limb.dislocationTimer *= 0.5f;
		}

		if (line != null)
		{
			line.enabled = false;
		}
	}
}
