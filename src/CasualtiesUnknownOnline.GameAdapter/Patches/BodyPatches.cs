using System;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using HarmonyLib;
using UnityEngine;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Body patches: a remote clone's NATIVE per-frame pass is skipped. Physics
/// (FixedUpdate) and the whole per-frame simulation (Body.Update — health/
/// temperature/radiation, ground queries that can damage blocks under the clone
/// (Body.cs:2702-2711), sounds (clones were audible to the local player), RNG
/// consumption) are skipped. Only the animator-driven visuals (HandleVisuals,
/// Body.cs:3123+) plus the few visual-input fields it reads (grounded,
/// crouchAmount) are maintained on a guest. On the HOST the same clone is also
/// the vitals model: <see cref="HostVitalsPass"/> runs the five vital-sign stages
/// and <c>Limb.Update</c> explicitly in its fixed step, under the suppression
/// patches. See the "A remote player is a clone of the scene's own character" section of docs/en/internals/game-internals.md.
/// </summary>
internal static class BodyPatches
{
	/// <summary>
	/// <c>Limb.Update</c> resolved once for the host's simulated clone: its own engine
	/// update is skipped for every remote clone, so the host runs the pass explicitly
	/// inside <see cref="HostVitalsPass"/> in the same fixed step as the body stages.
	/// </summary>
	private static readonly MethodInfo LimbUpdateMethod =
		AccessTools.Method(typeof(Limb), "Update")
		?? throw new InvalidOperationException("Limb.Update not found.");

	/// <summary>
	/// Run the limb half of the vitals pass for a host-simulated clone, in the game's own
	/// per-limb order. A dismembered limb is inactive natively (the game never runs its
	/// update), and a limb whose GameObject is off carries no pass either; both are skipped
	/// instead of advancing a wound that no longer exists.
	/// </summary>
	internal static void RunLimbUpdates(Body body)
	{
		foreach (var limb in body.limbs)
		{
			if (limb == null || limb.dismembered || !limb.gameObject.activeSelf) // Unity objects — ==
			{
				continue;
			}

			LimbUpdateMethod.Invoke(limb, []);
		}
	}

	[HarmonyPatch(typeof(Body), "FixedUpdate")]
	internal static class BodyFixedUpdatePatch
	{
		// GetComponentInParent: the driver lives on the Body GameObject.
		// == null: Unity object (a missing component is managed-null, same check).
		// A remote clone and a dead/unconscious carried body (the pinned-ragdoll
		// presentation) skip the original physics step. Their per-frame pass is
		// BodyUpdatePatch's call: a guest's clone gets visuals only, the pinned
		// ragdoll runs its vitals stages, and the HOST additionally runs the
		// vitals pass on its clone from HostVitalsDriver.FixedUpdate. A
		// conscious/alive carried rider does NOT skip: the carry relation owns
		// its transform, not its simulation, so it keeps the whole native pass.
		private static bool Prefix(Body __instance) =>
			!NoClipFlight.Owns(__instance)
			&& !CarriedBodySimulation.SkipsNativeSimulation(
				__instance.GetComponentInParent<RemoteBodyDriver>() != null,
				CarriedBodyDriver.IsCarrying(__instance),
				__instance.alive,
				__instance.conscious)
			&& (PatchBridge.Impl is not { IsWaitingForReady: true }
				|| __instance != PlayerCamera.main?.body); // Unity object — ==
	}


	[HarmonyPatch(typeof(Limb), "Update")]
	internal static class LimbUpdatePatch
	{
		// Limb.Update (Limb.cs:498+) simulates wounds/infection, writes shader
		// params from those numbers and consumes Random (Limb.cs:535) — none of
		// it applies to a guest's render clone (its vitals are not simulated on
		// that client). The host's clone is the model instead: HostVitalsPass
		// calls Limb.Update explicitly inside its fixed step, and this prefix
		// admits that call through HostVitalsPass.IsActive. Every LOCAL body's
		// limbs keep simulating, carried or not (no alive guard in it). The limb
		// pass is the limb half of the carried-body family, decided by the proxy
		// flag alone (CarriedBodySimulation.RunsLimbSimulation).
		// GetComponentInParent: the driver lives on the Body GameObject.
		// == null: Unity object (a missing component is managed-null, same check).
		// The host's simulated clone is the one exception: HostVitalsPass runs this
		// pass explicitly inside its fixed step, where every native side effect is
		// suppressed and the limb belongs to the model, not to the render proxy.
		private static bool Prefix(Limb __instance) =>
			HostVitalsPass.IsActive
			|| CarriedBodySimulation.RunsLimbSimulation(
				__instance.GetComponentInParent<RemoteBodyDriver>() != null);
	}

	[HarmonyPatch(typeof(Body), nameof(Body.TryStepUp))]
	internal static class StepUp
	{
		private static bool Prefix(Body __instance) => !NoClipFlight.Owns(__instance);
	}

	[HarmonyPatch(typeof(Body), nameof(Body.StartClimbing))]
	internal static class Climb
	{
		private static bool Prefix(Body __instance) => !NoClipFlight.Owns(__instance);
	}

	// Native explosions and gunfire apply hearing loss and knockout by
	// distance, independently of contact with the body's colliders.
	[HarmonyPatch(typeof(Body), nameof(Body.HasHearingProtection))]
	internal static class FlightHearing
	{
		private static void Postfix(Body __instance, ref bool __result)
		{
			__result |= NoClipFlight.Owns(__instance);
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), "HandleAmbientSound")]
	internal static class FlightWind
	{
		private static void Prefix(PlayerCamera __instance, ref float ___windvol)
		{
			// Attack recoil may arrive after Body.Update. The native wind loop
			// reads rigidbody velocity even while simulation is disabled.
			if (NoClipFlight.Active && __instance == PlayerCamera.main)
			{
				__instance.body.rb.velocity = Vector2.zero;
				___windvol = 0f;
			}
		}
	}

	[HarmonyPatch(typeof(Body), "Attack")]
	internal static class BodyAttackPatch
	{
		// Snapshot entity health around a real native swing. Body.Attack
		// writes health directly. Gunfire has a separate write in Shoot.
		// FindObjectsOfType per swing is fine — attacks are low-frequency (1-2 Hz).
		private sealed class AttackState
		{
			internal bool WillRun;
			internal bool ToolStarted;
			internal PlayerCombatSync.Swing? Strike;
			internal bool IsLocalBody;
			internal float Recovery;
			internal string? AttackAnim;
			internal List<(BuildingEntity, float)> Entities = [];
			internal IDisposable? SoundScope;
		}

		private static void Prefix(Body __instance, AttackInfo atk, out AttackState __state)
		{
			// A postfix can't tell a real swing from a no-op: attackCooldown is
			// also > 0 for a no-op while a previous cooldown is still active.
			// Capture the exact guard the original checks (Body.cs:1843, 1885).
			// The character-sound capture scope: string Sound.Play calls that
			// run inside the native attack are the swing/exert sounds. A render
			// clone never attacks — no scope, no capture (its Body.Update is
			// already skipped, this is the belt-and-braces guard).
			var isLocalBody = PlayerCamera.main != null && PlayerCamera.main.body == __instance
				&& !CarriedBodyDriver.IsCarrying(__instance);
			var starts = __instance.conscious && __instance.attackCooldown <= 0f;
			__state = new AttackState
			{
				WillRun = starts && isLocalBody && atk.doAttackAnim,
				Strike = starts && isLocalBody ? PatchBridge.PlayerCombat?.PlayerCombat.Prepare(__instance, atk) : null,
				// Attack returns whether it hit a target. Driving a drill through air also starts the motor.
				ToolStarted = starts && isLocalBody && !atk.doAttackAnim && CallContext.IsWithin(CallContext.Origin.CharacterItemUse),
				Recovery = starts && isLocalBody && PatchBridge.Impl?.IsSessionActive == true
					? MeleeRecovery.Multiplier(__instance.stamina, __instance.actualStaminaStrength, atk.physicalSwing, atk.staminaUse > 0f)
					: 1f,
				IsLocalBody = isLocalBody,
				AttackAnim = atk.attackAnim != null ? atk.attackAnim.name : null, // Unity object — ==
				SoundScope = isLocalBody
					? CallContext.Enter(CallContext.Origin.CharacterAttack)
					: null,
			};

			if (!starts)
			{
				return;
			}

			foreach (var entity in Object.FindObjectsOfType<BuildingEntity>())
			{
				__state.Entities.Add((entity, entity.health));
			}
		}

		private static void Postfix(Body __instance, AttackInfo atk, ref bool __result, float ___bonusStrength, AttackState __state)
		{
			__state.SoundScope?.Dispose();
			if (__state.ToolStarted && __instance.attackCooldown > 0f && PatchBridge.Impl?.IsSessionActive == true)
			{
				DrillMotor.Started(__instance);
			}

			if (__state.Strike is { } swing && __instance.attackCooldown > 0f)
			{
				__result = PatchBridge.PlayerCombat?.PlayerCombat.Commit(__instance, atk, ___bonusStrength, swing, __result) ?? __result;
			}

			if (__state.Recovery > 1f && __instance.attackCooldown > 0f)
			{
				// Scale the completed native cooldown, including contact and stimulant modifiers.
				__instance.attackCooldown *= __state.Recovery;
				if (PlayerCamera.main.lastAttackCool > 0f)
				{
					PlayerCamera.main.lastAttackCool = __instance.attackCooldown;
				}
			}

			if (__state.WillRun)
			{
				PatchBridge.Impl?.OnArmSwing();
				if (__state.IsLocalBody && __state.AttackAnim is { } prefab)
				{
					// The original computes the swing vector after the guard
					// (Body.cs:1854) and instantiates the anim after the sound
					// (Body.cs:1913). Recompute the same facts in the postfix:
					// isRight/targetLookPos/arm are the final values the
					// original used for the visual.
					var direction = ((Vector2)__instance.targetLookPos - (Vector2)__instance.limbs[1].transform.position).normalized;
					PatchBridge.Impl?.OnAttackAnim(prefab, direction, __instance.isRight, __instance.limbs[1].transform.position);
				}
			}

			foreach (var (entity, before) in __state.Entities)
			{
				if (entity != null && entity.health < before) // Unity object — ==
				{
					PatchBridge.Impl?.OnBuildingEntityDamaged(entity, before - entity.health, playHitSound: true, playHitFlash: true);
				}
			}
		}
	}

	/// <summary>
	/// Body.TryExertSound (Body.cs:2103-2109) plays one of the four exert clips
	/// when its Random gate passes — the call-identity scope around it lets the
	/// Sound.Play patch report the exact chosen clip. Called directly by Attack/
	/// Jump/other body actions and patched once here instead of at every call
	/// site (whole-family coverage).
	/// </summary>
	[HarmonyPatch(typeof(Body), "TryExertSound")]
	internal static class BodyTryExertSoundPatch
	{
		private static void Prefix(Body __instance, out IDisposable? __state) =>
			__state = __instance.GetComponentInParent<RemoteBodyDriver>() == null
				? CallContext.Enter(CallContext.Origin.CharacterExert)
				: null;

		private static void Postfix(IDisposable? __state) => __state?.Dispose();
	}

	/// <summary>
	/// Body.FootStep (Body.cs:1169-1184) is the single entry point for every
	/// player step sound: animation events, jump/walljump take-off, and the
	/// landing roll all call it. On the local body (never a render clone) it
	/// opens the CharacterFootstep scope so the string/AudioClip Sound.Play
	/// patches capture the exact step clip. The step-surface prefix is stored
	/// for the AudioClip overload: material/water steps are RandomStepSound
	/// clips under Sounds/footstep/&lt;step&gt;/ and need the prefix to make a
	/// loadable string resource.
	/// </summary>
	[HarmonyPatch(typeof(Body), "FootStep")]
	internal static class BodyFootStepPatch
	{
		private sealed class FootstepState
		{
			internal IDisposable? Scope;
			internal string? StepPathPrefix;
		}

		private static void Prefix(Body __instance, out FootstepState __state)
		{
			FootstepSoundCapture.ClearStepPathPrefix();
			if (__instance.GetComponentInParent<RemoteBodyDriver>() != null)
			{
				__state = new FootstepState();
				return;
			}

			var standingOn = Traverse.Create(__instance).Field("standingOn");
			var prefix = __instance.bodyAffect.wasWater
				? "footstep/Water"
				: standingOn.FieldExists() && standingOn.GetValue() is BlockInfo blockInfo
					? "footstep/" + blockInfo.stepsound
					: null;
			FootstepSoundCapture.SetStepPathPrefix(prefix);
			__state = new FootstepState
			{
				Scope = CallContext.Enter(CallContext.Origin.CharacterFootstep),
				StepPathPrefix = prefix,
			};
		}

		private static void Postfix(FootstepState __state)
		{
			__state.Scope?.Dispose();
			FootstepSoundCapture.ClearStepPathPrefix();
		}
	}

	/// <summary>
	/// Body.HandleGroundedState (Body.cs:2594) is the landing-impact entry:
	/// on the local body it opens the CharacterLandingImpact scope around the
	/// frame, so the impactLarge/Medium/Small AudioClip calls (Body.cs:2729-2737)
	/// report as landing impacts. The nested FootStep call inside the same
	/// method runs in the innermost CharacterFootstep scope and reports as a
	/// footstep. The postfix additionally reports the landing presentation
	/// (the Grounded clip + optional DustSmall/DustBig) as a dedicated one-shot
	/// event for the peers' render clones.
	/// </summary>
	[HarmonyPatch(typeof(Body), "HandleGroundedState")]
	internal static class BodyHandleGroundedStatePatch
	{
		private sealed class LandingState
		{
			internal IDisposable? Scope;
			internal bool IsLocalBody;
			internal bool WasGrounded;
		}

		private static bool Prefix(Body __instance, out LandingState __state)
		{
			__state = new LandingState
			{
				IsLocalBody = __instance.GetComponentInParent<RemoteBodyDriver>() == null
					&& !CarriedBodyDriver.IsCarrying(__instance), // Unity objects — ==
				WasGrounded = __instance.grounded,
			};
			// A carried body has no ground contact of its own — the carrier under
			// it is the one standing on the terrain — so the whole native ground
			// pass stays with the carrier: the landing dust and the Grounded
			// clip, the impact/footstep sounds, the toxicity and slippery reads,
			// and the low-health-block damage query (Body.cs:2702-2711) a guest
			// rider could otherwise run against the world from a position it is
			// only being carried at. `grounded` stays false, which also keeps the
			// native auto-stand (Body.cs:2364-2367) out of reach of a body whose
			// velocity is the carrier's.
			if (NoClipFlight.Owns(__instance) || CarriedBodySimulation.CarrierOwnsGroundContact(
				CarriedBodyDriver.IsCarrying(__instance),
				__instance.alive,
				__instance.conscious))
			{
				__instance.grounded = false;
				var fields = Traverse.Create(__instance);
				fields.Field("slidingLeft").SetValue(false);
				fields.Field("slidingRight").SetValue(false);
				return false;
			}

			if (__state.IsLocalBody)
			{
				__state.Scope = CallContext.Enter(CallContext.Origin.CharacterLandingImpact);
			}

			return true;
		}

		private static void Postfix(Body __instance, LandingState __state)
		{
			__state.Scope?.Dispose();
			if (!__state.IsLocalBody || __state.WasGrounded || !__instance.grounded)
			{
				return;
			}

			var cloudSize = LandingCloudSize(__instance);
			if (cloudSize != 0)
			{
				var originalSize = Traverse.Create(__instance).Field("origColSize").GetValue<Vector2>();
				var position = (Vector2)__instance.transform.position + Vector2.down * (originalSize.y * 0.5f);
				PatchBridge.Impl?.OnCharacterLandingVisual(cloudSize, position, __instance.rb.velocity.x);
			}
			else
			{
				// A soft landing still replays the Grounded clip on the clone,
				// even though no dust was spawned.
				PatchBridge.Impl?.OnCharacterLandingVisual(0, Vector2.zero, 0f);
			}
		}

		private static byte LandingCloudSize(Body body)
		{
			var impact = body.lastTimeStepVelocity.y;
			if (impact >= -body.jumpSpeed * 0.35f)
			{
				return 0;
			}

			return impact < -body.jumpSpeed - 5f
				? CharacterLandingVisualMsg.CloudBig
				: CharacterLandingVisualMsg.CloudSmall;
		}
	}
	[HarmonyPatch(typeof(Body), "WearWearable")]
	internal static class WearWearablePatch
	{
		// An item went on a body part (mouth/hat/back…, Body.cs:1480) — the
		// peer's clone shows it only after a snapshot, so re-report right away
		// (the 1 Hz throttle alone reads as a delay on the peer's clone).
		// Wearing is ALSO the one item-left-the-world path that never reaches
		// PickUpItem: the touch auto-wear (Body.cs:527) and the radial-menu
		// drag (PlayerCamera.cs:1642) call WearWearable directly, so a world
		// item worn straight off the ground stayed in the world table and the
		// host's same-spot item was never removed ("worn — still on the
		// ground"; a late joiner could even pick up the ghost and wear it too
		// — one item id live in four places). The world-item verdict must be
		// captured in the PREFIX, before the wear re-parents the item (after
		// SetParent(limb) the IsWorldItem chain read false), together with the
		// ground position for the id-less generation-time binding.
		//
		// The placement guard runs FIRST, before anything is reported: native
		// WearWearable resolves the declared limb name (LimbByName, Body.cs:1493)
		// and dereferences the result on the next line (:1494), so a garment whose
		// limb this body does not carry is a NullReferenceException inside the game.
		// What the call did travels in __state, because Harmony runs the postfix
		// even when a prefix skipped the original: a refused wear must not send the
		// "inventory changed" snapshot the postfix owes a wear that landed.
		private static bool Prefix(Body __instance, Item item, out WearOutcome __state)
		{
			__state = WearOutcome.Refused;
			if (CannotBePlaced(__instance, item, out var refusedLimb))
			{
				PatchBridge.Wearable?.ReportWearPlacementRefused(item.id, refusedLimb);
				return false;
			}

			__state = ItemWorldSync.IsWorldItem(item) ? WearOutcome.WorldItem : WearOutcome.CarriedItem;
			if (__state == WearOutcome.WorldItem)
			{
				PatchBridge.Impl?.OnItemPickupStart(item); // the ground position, before the wear re-parents the item
			}

			return true;
		}

		/// <summary>What the wear call did, carried from the prefix to the postfix.</summary>
		private enum WearOutcome
		{
			/// <summary>The placement guard took the call: nothing was worn and nothing is reported.</summary>
			Refused,

			/// <summary>A world item went on a body part: the pickup report owns it.</summary>
			WorldItem,

			/// <summary>An item of the body's own inventory went on a body part: the slot-move report owns it.</summary>
			CarriedItem
		}

		/// <summary>
		/// The placement guard's own rule: true when the native call must not run
		/// because the garment declares a limb this body does not carry. The answer
		/// comes from <see cref="GameWearPlacement"/>, the same rule that places the
		/// cross-player chain's wears, so there is one predicate rather than two.
		/// </summary>
		private static bool CannotBePlaced(Body body, Item item, out string limbName)
		{
			limbName = "";
			return item != null // Unity object — ==
				&& GameWearPlacement.Refuses(body, item.Stats, out limbName);
		}

		private static void Postfix(Item item, WearOutcome __state)
		{
			if (__state == WearOutcome.Refused)
			{
				// The placement guard refused the wear: the item never left where it
				// was, so there is nothing local to re-report and no snapshot to send.
				return;
			}

			if (RemoteDragProxyQuery.IsProxy(item))
			{
				// The release window took the call (R10's wear, PlayerCamera.cs:1642):
				// the native body never ran on this client, so there is nothing local to
				// report — not even the "re-report right away" below, which would state an
				// unchanged local inventory. The owner's replay reports the wear.
				return;
			}

			// Report only a wear that actually landed: the item is parented to
			// a limb (Body.cs:1508). Failed paths (already worn, limb missing,
			// DoPickupCheck fail) never move the item — it stays a world item,
			// no report. The drop-out-of-slot → wear-in sequence is a
			// body-internal reorder and cancels inside the pickup sync (same
			// as a re-pick) — reusing OnItemPickedUp buys all of that.
			// A wear STRAIGHT FROM THE INVENTORY (hand/backpack → limb, the
			// radial menu's center drop) is a slot-move, not a pickup — it
			// reports through the carried-fact chain with the limb wear
			// encoding (OnItemWorn); the peer's clone re-homes it the moment
			// the wear lands instead of waiting for the character snapshot.
			// A wearable craft product wears during the craft — its fact rides
			// the ONE craft report, so the wear fact is not reported here either.
			// The in-craft snapshot is withheld for the same reason (the early
			// exit below): RecipeTryMakePatch commits the report AFTER this native
			// call and asks for the snapshot that follows it, so a snapshot taken
			// here would overtake the report that explains the change — a peer
			// reads the consumed material and the product as moves without an
			// event (ticket craft-carried-fact-retirement).
			var inCraft = CallContext.IsWithin(CallContext.Origin.Craft);
			if (!inCraft && item.transform.parent != null && item.transform.parent.GetComponent<Limb>() != null) // Unity objects — ==
			{
				if (__state == WearOutcome.WorldItem)
				{
					PatchBridge.Impl?.OnItemPickedUp(item);
				}
				else
				{
					PatchBridge.Impl?.OnItemWorn(item);
				}
			}

			if (inCraft)
			{
				return; // the craft postfix sends the one immediate re-report, after the report is committed
			}

			// The item fact goes FIRST and the snapshot SECOND. The peers compare an arriving
			// snapshot against the facts they already hold, so a snapshot carrying this wear
			// before its event reads as a move the fact table never saw and fires the
			// divergence pair on every viewer (batch 20261025-b, one pair per wear). The
			// pending-drop deferral inside OnInventoryChanged still owns the drop carrier,
			// whose report cannot be sent from this call site.
			PatchBridge.Impl?.OnInventoryChanged();
		}
	}

	[HarmonyPatch(typeof(Body), "DropWearable")]
	internal static class DropWearablePatch
	{
		// An item came off a body part (Body.cs:1521) — the peer's clone
		// re-renders via the snapshot. The drop report (item domain entry +
		// instance id) is NOT duplicated here: the guarded Prefix in
		// BodyItemPatches already fires it into the merged drop report (one
		// drop = one report), and a second report here would materialize and
		// re-place the same item ("dropped — immediately desynced").
		private static void Postfix(Item item) => PatchBridge.Impl?.OnInventoryChanged();
	}

	[HarmonyPatch(typeof(Body), "Start")]
	internal static class BodyStartPatch
	{
		private static void Postfix(Body __instance)
		{
			if (PatchBridge.Impl?.IsSessionActive != true)
			{
				return;
			}

			var bodies = Object.FindObjectsOfType<Body>();
			if (bodies.Length < 2)
			{
				return;
			}

			foreach (var other in bodies)
			{
				if (other == __instance)
				{
					continue;
				}

				var self = __instance.transform.parent?.GetComponentsInChildren<Collider2D>();
				var otherColliders = other.transform.parent?.GetComponentsInChildren<Collider2D>();
				if (self is null || otherColliders is null) // arrays — reference checks are fine
				{
					continue;
				}

				foreach (var a in self)
				{
					foreach (var b in otherColliders)
					{
						Physics2D.IgnoreCollision(a, b, true);
					}
				}
			}
		}
	}
}
