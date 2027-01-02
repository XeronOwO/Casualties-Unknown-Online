using System;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// The Traverse-accessed game members' type contracts — the silent-failure
/// guard for the reflection reads/writes. Traverse.GetValue&lt;T&gt; requires the
/// EXACT field type (a byte field read as int threw InvalidCastException and
/// the geyser report died silently — 1545837; a SetValue with the wrong type
/// killed the peer's rumble+spout, 71a804a). EVERY field/property the adapter
/// touches through reflection is declared here with its exact game type — a
/// game update that renames or retypes a member fails the test run BEFORE the
/// game launches, instead of killing the report at runtime.
///
/// The ExpectedType column is three-state: a <see cref="Type"/> (BCL types the
/// test project can compile against — exact match), a string (a game/Unity
/// type NAME, resolved via <see cref="GameAssemblyHost.ResolveType"/> — exact
/// match; an unresolvable name is itself a violation, never a skip), or null
/// (existence-only — members read WITHOUT a generic type argument, where the
/// adapter does not depend on the type).
/// </summary>
[Trait("Category", "Integration")]
public class GameFieldContractTests
{
	private enum Kind
	{
		Field,
		Property,
	}

	/// <summary>The declared contracts — one row per Traverse-accessed member.
	/// The type is what the game assembly declares TODAY; the adapter's
	/// GetValue/SetValue calls must keep matching it exactly.</summary>
	private static readonly (string Type, string Member, Kind MemberKind, object? ExpectedType, string Why)[] Declared =
	[
		// Geyser — the historical silent-kill guards.
		("GeyserScript", "liquidType", Kind.Field, typeof(byte), "read as byte — a GetValue<int> threw InvalidCastException and killed the geyser report (1545837)"),
		("GeyserScript", "rumbleTime", Kind.Field, typeof(float), "the TryRumble transition edge (TrapGeyserPatch)"),
		// Turret.
		("TurretScript", "timeSinceFired", Kind.Property, typeof(float), "the fire skin/lamp timeline (TrapStateActions, #131)"),
		("TurretScript", "didShoot", Kind.Field, typeof(bool), "the reload latch (TrapStateActions)"),
		("TurretScript", "didBeep", Kind.Field, typeof(bool), "the discovery-branch latch (TrapStateActions)"),
		("TurretScript", "explodeCount", Kind.Field, typeof(float), "the self-destruct accumulation (TrapTurretPatch.SelfDestructPatch)"),
		("CustomItemBehaviour", "item", Kind.Field, "Item", "the native object whose expiry can change the scene (CustomItemExpiryPatch)"),
		("TurretScript", "build", Kind.Field, "BuildingEntity", "the building ref — health kill + collider disable (TrapEffectApplier, TrapVisualReplay)"),
		("FanTrap", "spr", Kind.Field, "UnityEngine.SpriteRenderer", "whether Unity will run the visible fan's render callback (FanTrapPatches)"),
		("FanTrap", "speedMult", Kind.Field, typeof(float), "whether an offscreen fan has usable blades (FanTrapPatches)"),
		("FanTrap", "front", Kind.Field, typeof(bool[]), "the native blade crossing state shared by visible and offscreen hits (FanTrapPatches)"),
		("FanTrap", "fanProgress", Kind.Field, typeof(float), "the native cycle phase before checking an offscreen hit (FanTrapPatches)"),
		// The one-shot trap latches (TrapStateActions + the trigger patches + the guest replays).
		("ShuttleStartOpen", "activated", Kind.Field, typeof(bool), "the door's one-shot latch (TrapStateActions.ApplyShuttleDoor, TrapShuttleDoorPatch, TrapVisualReplay)"),
		("ShuttleStartOpen", "progress", Kind.Field, typeof(float), "the door's animation time — the elapsed-jump replay sets it to land at the host's current state (TrapVisualReplay.ReplayShuttleDoor)"),
		("ShuttleStartOpen", "playedSound", Kind.Field, typeof(bool), "the 2 s pre-warning sound latch, set by the elapsed replay (TrapVisualReplay)"),
		("ShuttleStartOpen", "didTalk", Kind.Field, typeof(bool), "the 4 s talk latch, set by the elapsed replay (TrapVisualReplay)"),
		("SpikeStabberScript", "activated", Kind.Field, typeof(bool), "the spike's one-shot latch (TrapStateActions.ApplySpike, TrapVisualReplay.ReplaySpike)"),
		("MedStationScript", "didHeal", Kind.Field, typeof(bool), "the med-station one-shot (TrapStateActions.ApplyMedStation, TrapMedStationPatch)"),
		("BatteryRecharger", "firstTime", Kind.Field, typeof(bool), "the charger's one-shot (TrapStateActions.ApplyBattery)"),
		("BatteryRecharger", "items", Kind.Field, "Item[]", "the two charging batteries (BatteryChargerBindings)"),
		("BatteryRecharger", "joints", Kind.Field, "UnityEngine.FixedJoint2D[]", "the battery attachments (BatteryChargerBindings)"),
		("StalactiteDropper", "dropped", Kind.Field, typeof(bool), "the dropper's one-shot (TrapStateActions.ApplyStalactite)"),
		("SoundCannon", "spent", Kind.Field, typeof(bool), "the cannon's one-shot (TrapStateActions.ApplySoundCannon, TrapSoundCannonPatch)"),
		("SoundCannon", "charging", Kind.Field, typeof(bool), "the local charge that must finish even if a peer fires first (SoundCannon.Update)"),
		("CaveTickSpawner", "started", Kind.Field, typeof(bool), "the nest's one-shot (TrapStateActions.ApplyCaveTicks, TrapCaveTickSpawnerPatch)"),
		("BearTrap", "activated", Kind.Field, typeof(bool), "the clamp/release latch (TrapStateActions, TrapBearTrapPatch)"),
		("BarbedFence", "soundPlayCooldown", Kind.Field, typeof(float), "fence contact sound (TrapStateActions, TrapBarbedFencePatch)"),
		("JumpPadScript", "cooldown", Kind.Field, typeof(float), "limb launch and blink (TrapStateActions, TrapJumpPadPatch)"),
		("MineScript", "pressed", Kind.Field, typeof(bool), "the mine's press latch edge (TrapMinePressPatch, MineStateActions.ApplyPress)"),
		("MineScript", "exploded", Kind.Field, typeof(bool), "the mine's consumption latch (MineStateActions, TrapMineExplosionPatch)"),
		// The crystal family (internal types, dynamically patched — object __instance).
		("CrystalElectric", "cooldown", Kind.Field, typeof(float), "the shared shock cooldown (CrystalStateActions.ApplyCrystalElectric)"),
		("CrystalUnstable", "timer", Kind.Field, typeof(float), "the 5 s pre-explosion ticking (TrapCrystalPatch.UnstableUpdatePatch)"),
		("CrystalUnstable", "timerStarted", Kind.Field, typeof(bool), "the ticking's start latch edge (TrapCrystalPatch.UnstableTimerStartPatch, CrystalUnstableAccess.IsTimerStarted)"),
		("CrystalBehaviour", "light", Kind.Field, null, "the crystal's Light2D — read UNTYPED (CrystalTickingReplay's glow ramp; the type lives in the URP assembly, not the reference graph)"),
		("CrystalEnemy", "sprite", Kind.Field, null, "the crystal's renderer sprite — read UNTYPED (CrystalEnemyTintAccess captures/applies the exact post-SetColor color)"),
		("CrystalEnemy", "light", Kind.Field, null, "the crystal's Light2D — read UNTYPED (CrystalEnemyTintAccess captures/applies the exact post-SetColor light intensity)"),
		("CrystalEnemy", "stuck", Kind.Field, typeof(bool), "the enemy's stuck latch — read as bool (EnemyStunPresentation captures the host's CrystalEnemy stun presentation flag)"),
		("CrystalEnemy", "timeBeforeAttack", Kind.Field, typeof(float), "the wind-up countdown — read as float (CrystalWindupPresentation.CaptureAmount)"),
		("CrystalEnemy", "rend", Kind.Field, "UnityEngine.LineRenderer", "the telegraph renderer — read as LineRenderer (CrystalWindupPresentation)"),
		("CrystalMetamorphic", "activated", Kind.Field, typeof(bool), "the touch latch (TrapCrystalPatch.MetamorphicTouchedPatch)"),
		("CrystalShy", "activated", Kind.Field, typeof(bool), "shared exchange latch"),
		("CrystalHealing", "activated", Kind.Field, typeof(bool), "shared healing latch"),
		("GunmineScript", "didReload", Kind.Field, typeof(bool), "the native gun mine reload latch"),
		("ColdPuffScript", "build", Kind.Field, "BuildingEntity", "cold puff hit before Start"),
		("PusSackScript", "build", Kind.Field, "BuildingEntity", "offscreen sack rupture"),
		("PusSackScript", "broke", Kind.Field, typeof(bool), "sack consumption on snapshot restore"),
		("CrystalKinetic", "cooldown", Kind.Field, typeof(float), "kinetic launch cooldown"),
		("CrystalEMP", "activated", Kind.Field, typeof(bool), "the TryEMP latch (TrapCrystalPatch.EmpTryEMPPatch, mirrored by CrystalStateActions.ApplyCrystalEMP — the crystal's own Update returns unless it is set, CrystalEMP.cs:54-58)"),
		("CrystalMimic", "activated", Kind.Field, typeof(bool), "the touch/hit latch (CrystalMimicAccess, TrapCrystalPatch mimic patches, TrapStateActions.ApplyCrystalMimic)"),
		("CrystalMetamorphic", "activated", Kind.Field, typeof(bool), "the metamorphic one-shot latch — the guard its own Touched checks before rolling its 1..4 drops (CrystalMetamorphic.cs:18-21/:27-33), mirrored by CrystalStateActions.ApplyCrystalMetamorphic"),
		("CrystalBehaviour", "effects", Kind.Field, null, "native effect list read by CrystalEffectAccess.Find and populated during crystal layout repair"),
		// The trader domain.
		("TraderScript", "desiredPos", Kind.Field, "UnityEngine.Vector2", "the walk target (TradeExecutor)"),
		("TraderScript", "freeAmount", Kind.Field, typeof(int), "the free-give quota (TradeExecutor.Read, TradeStateSync)"),
		("TraderScript", "freeDressing", Kind.Field, typeof(bool), "the dressing-gift latch (TradeExecutor, TradeStateSync)"),
		("TraderScript", "didHug", Kind.Field, typeof(bool), "the hug latch (TradeExecutor, TradeStateSync)"),
		("TraderScript", "build", Kind.Field, "BuildingEntity", "the health state (TradeExecutor.Read)"),
		// The world-defining members (HarmonyTraverse — the FieldOfWorld dynamic-name set).
		("Openable", "code", Kind.Field, typeof(string), "the keypad code — lazy-generated per side otherwise (KeypadCodeTable.EnsureCode, EntitySpawnSync)"),
		("WorldGeneration", "runSettings", Kind.Field, typeof(Dictionary<string, object>), "STATIC — the layer-switch source (HarmonyTraverse.ReadRunSettings)"),
		("WorldGeneration", "generatingWorld", Kind.Field, typeof(bool), "the public generation flag (HarmonyTraverse.IsGenerating)"),
		("WorldGeneration", "instantiatingWorld", Kind.Field, typeof(bool), "the private chunk-instantiation flag (HarmonyTraverse.IsGenerating field ref)"),
		("WorldGeneration", "worldBlocks", Kind.Field, typeof(ushort[,]), "the block table (HarmonyTraverse.ReadWorldBlocks)"),
		("WorldGeneration", "loadingObject", Kind.Field, "UnityEngine.GameObject", "the loading-screen holder (HarmonyTraverse.ReadLoadingObject)"),
		("WorldGeneration", "genRects", Kind.Field, "UnityEngine.RectTransform[]", "the loading-screen rects (HarmonyTraverse.ReadGenRects)"),
		("WorldGeneration", "biomeOverride", Kind.Field, "WorldGeneration+OverrideSceneType", "the biome override enum (HarmonyTraverse.ReadBiomeOverride)"),
		("WorldGeneration", "biomeDepth", Kind.Field, typeof(int), "the biome depth (HarmonyTraverse.ReadBiomeDepth)"),
		("WorldGeneration", "totalTraveled", Kind.Field, typeof(int), "the total-traveled counter (HarmonyTraverse.ReadTotalTraveled)"),
		("RadiationLine", "timeGone", Kind.Field, typeof(float), "the radiation line's authoritative descent (RadiationLineSync reads via Traverse — exact float)"),
		("PreRunScript", "runSettings", Kind.Field, typeof(Dictionary<string, object>), "instance — the menu's run settings (HarmonyTraverse.ReadPreRunRunSettings)"),
		// Enemy sync.
		("SpiderHandler", "biteCooldown", Kind.Field, typeof(float), "the host-side bite gate read/written by EnemyCombatDirector for host-ordered bites (SpiderHandler.cs:39/146)"),
		("ElderThornbackBehaviour", "timeChecked", Kind.Field, typeof(float), "the 1 s horror/stamina tick edge (EnemyProximityPatches)"),
		("ElderThornbackBehaviour", "build", Kind.Field, "BuildingEntity", "the death-reward health check (EnemyProximityPatches)"),
		("XalorisScript", "lastTime", Kind.Field, typeof(float), "the 0.5 s septic-tick edge (EnemyProximityPatches)"),
		// Character/item bodies.
		("Body", "movingAllowed", Kind.Field, typeof(bool), "carried-body movement (BodyUpdatePatch, CarriedBodyPlacement)"),
		("Body", "secondCheckTime", Kind.Field, typeof(float), "the host clone's first-pass derived values are forced by HostVitalsBodies.SeedDerivedState"),
		("Body", "halfSecondCheckTime", Kind.Field, typeof(float), "the host clone's first-pass encumbrance/immunity refresh is forced by HostVitalsBodies.SeedDerivedState"),
		("Limb", "infectionCheckTime", Kind.Field, typeof(float), "the host clone's limb infection roll is disabled by pinning this private check timer at seed"),
		("LiquidAffect", "rb", Kind.Field, "UnityEngine.Rigidbody2D", "the one-time backfill when a frozen item goes dynamic (ItemPositionFollow)"),
		("LiquidAffect", "item", Kind.Field, "Item", "the native lava destruction target on a dynamic guest copy (LiquidAffectPatches)"),
		("GrabberPlant", "grabBody", Kind.Field, "UnityEngine.Rigidbody2D", "the grab latch (TrapGrabberPlantPatch)"),
		// The talker domain.
		("Talker", "currentString", Kind.Field, typeof(string), "the bubble-text latch (TalkerPatch, SpeechSync.Replay)"),
		("Talker", "timeSinceTalked", Kind.Field, typeof(float), "reset on replay so the next bubble fires (SpeechSync.Replay)"),
		("Talker", "text", Kind.Field, null, "the lazily-created TextMeshPro ref — read UNTYPED (SpeechSync.Replay); existence-only, the adapter never depends on its type"),
	];

	[Fact]
	public void DeclaredTable_EveryContractResolvesWithExactType()
	{
		var violations = new List<string>();
		foreach (var (typeName, memberName, memberKind, expected, why) in Declared)
		{
			var type = GameAssemblyHost.ResolveType(typeName);
			if (type == null)
			{
				violations.Add($"type {typeName} not found (renamed?)");
				continue;
			}

			var member = memberKind == Kind.Field
				? (MemberInfo?)type.GetField(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
				: type.GetProperty(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
			if (member == null)
			{
				violations.Add($"{typeName}.{memberName} ({memberKind}) not found (renamed?)");
				continue;
			}

			if (expected == null)
			{
				continue; // existence-only
			}

			var actualType = memberKind == Kind.Field ? ((FieldInfo)member).FieldType : ((PropertyInfo)member).PropertyType;
			if (expected is Type expectedType)
			{
				if (actualType != expectedType)
				{
					violations.Add($"{typeName}.{memberName} is {actualType.Name}, the adapter reads/writes {expectedType.Name} — {why}");
				}
			}
			else if (expected is string expectedName)
			{
				var resolved = GameAssemblyHost.ResolveType(expectedName);
				if (resolved == null)
				{
					violations.Add($"{typeName}.{memberName}: expected type '{expectedName}' could not be resolved — check the declared name");
				}
				else if (actualType != resolved)
				{
					violations.Add($"{typeName}.{memberName} is {actualType.Name}, the adapter reads/writes {expectedName} — {why}");
				}
			}
		}

		Assert.True(violations.Count == 0,
			$"game-field contracts broken against the game assembly ({violations.Count}):\n" + string.Join("\n", violations));
	}
}
