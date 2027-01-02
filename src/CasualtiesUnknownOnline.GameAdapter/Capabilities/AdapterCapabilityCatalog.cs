using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Capabilities;

/// <summary>
/// The adapter capability catalog: which gameplay system each patch belongs to,
/// and whether that system is one the vanilla game itself has (Required) or an
/// addition of ours (Optional). The split follows the user ruling recorded in
/// <c>docs/backlog/review/adapter-capability-catalog.md</c> — the yardstick is
/// whether the game has the feature, never how hard a capability is to fix.
///
/// The catalog is a declaration, not an installation path: stage 1 uses it to
/// print one report that names the broken system and its reason, while
/// <c>GameAdapter.Install</c> still applies the whole assembly all-or-nothing.
/// A patch class belongs to exactly ONE capability — the file it is authored in
/// is its unit — and the totality gate fails when a new patch class is added
/// without a home or a declared owner stops producing patch classes.
///
/// Optional here means "CUO's own addition", which is why the mod content
/// surface and the diagnostics hooks sit in their own groups: a
/// game update that breaks one of them must be able to leave the session running
/// (stage 2) instead of refusing multiplayer as a whole.
/// </summary>
internal static class AdapterCapabilityCatalog
{
	private static readonly AdapterCapabilityDefinition[] Declared =
	[
		new(
			AdapterCapabilityIds.Session,
			"Session lifecycle, world entry and local input gating",
			AdapterCapabilityKind.Required,
			[
				typeof(PreRunScriptStartPatch), typeof(PreRunScriptStartRunPatch), typeof(PreRunScriptLoadRunPatch),
				typeof(PreRunScriptIntroSkipPatch), typeof(PreRunScriptCharacterGateViewPatch), typeof(DesolateTooltipPatch),
				typeof(WorldGenerationSetGameWonPatch), typeof(SceneLoadPatches), typeof(PauseHandlerUpdatePatch),
				typeof(AdaptiveButtonInputPatch), typeof(PauseHandlerTogglePausePatch), typeof(PlayerCameraHandleInputPatch), typeof(PlayerCameraMenuExitPatches),
				typeof(NativeConsolePatches),
				typeof(PlayerCameraSetTimeScalePatch), typeof(PlayerCameraAutoTimeScaleSetPatch),
				typeof(PlayerCameraLastStandTimeScalePatch), typeof(PlayerCameraBrainFlashTimeScalePatch), typeof(PlayerCameraBriefFlashTimeScalePatch),
				typeof(PlayerCameraDoAlertPatch),
				typeof(PlayerCameraHandleUnconsciousScreenPatch),
				typeof(PlayerCameraSpectatorEffectsPatch), typeof(PlayerCameraSpectatorScreenShadersPatch),
				typeof(PlayerCameraCloseItemCustomizerPatch), typeof(PlayerCameraHandleCameraPositionPatch),
				typeof(MercEndingPatch), typeof(SurfaceBreachCutscenePatch), typeof(LabStoryPatches), typeof(EncounterMusicPatches),
				typeof(EndLabScriptUpdatePatch), typeof(CargoMinigameRaycastPatch), typeof(TurretScriptUpdatePatch),
				typeof(WorldGenerationRandomStepSoundPatch), typeof(CorpseScriptOnWillRenderObjectPatch),
				typeof(LocaleGetCharacterPatch), typeof(TalkerOnDestroyPatch), typeof(MoodleManagerSpectatorBodyPatch),
				typeof(GlobalDarkDarkenPatch), typeof(LifePodShakePatch), typeof(SteamCallbackPumpPatch),
			],
			[],
			// The four types ProbeGame() has always read; the report aggregates that probe
			// here instead of leaving it a separate statement whose result nothing consumes.
			[typeof(PlayerCamera), typeof(Body), typeof(PreRunScript), typeof(WorldGeneration)],
			[]),
		new(
			AdapterCapabilityIds.World,
			"World generation, blocks, fluids and world objects",
			AdapterCapabilityKind.Required,
			[
				typeof(WorldGenerationChallengePatch), typeof(WorldGenerationGenerateWorldPatch), typeof(WorldGenerationUpdatePatch), typeof(WorldGenerationGenerateOresPatch),
				typeof(WorldGenerationPlaceCrystalsPatch), typeof(WorldGenerationGetBlockInfoPatch), typeof(WorldGenerationSetBlockPatch),
				typeof(WorldGenerationUpdateChunkPatch),
				typeof(WorldGenerationDamageBlockPatch), typeof(WorldGenerationStructureDistributionPatch), typeof(GeneratedStructureBodiesPatch),
				// The native spawn height is a generation input, not the later physics pose.
				typeof(BodyPlaceBodyPatch), typeof(WorldGenPlacementProbePatch),
				typeof(SeededGenerationPatches.SeasonPatch), typeof(SeededGenerationPatches.CorpseCreatedPatch),
				typeof(SeededGenerationPatches.CorpseScriptDraw), typeof(SeededGenerationPatches.PlushScriptDraw),
				typeof(SeededGenerationPatches.NonDescriptCanDraw), typeof(SeededGenerationPatches.SurvivorNoteDraw),
				// The end-of-layer choice: the panel's own click and the descent sink it
				// reaches (a member's choice is reported; the pod's and the console's own
				// descents keep the game's semantics), and the panel's "Save and exit",
				// which takes a CUO cut instead of writing the game's native save.
				typeof(WorldGenerationContinueRunPatch), typeof(WorldGenerationRegenerateWorldPatch), typeof(WorldGenerationSaveAndExitPatch), typeof(WorldGenerationPanelVisibilityPatch),
				typeof(DrillPodUpdatePatch), typeof(DrillPodOnUsePatch), typeof(CargoDrillPodUsePatch), typeof(BlueHeartCutscenePatch), typeof(BlueHeartCanStartCutscenePatch),
				typeof(ExplosionBuildingSyncPatch), typeof(FluidSimulationPatch), typeof(FluidPlacementPatch), typeof(FluidAutoFillPatch), typeof(FluidDrinkPatch),
				typeof(BuildingEntityCheckDamagePatch), typeof(BuildingEntityStartPatch), typeof(GroundGlassPatch), typeof(LabGuardDoorPatches), typeof(OilPipePatch), typeof(LifepodPumpPatch),
				typeof(OpenablePatches), typeof(LockpingSoundPatches),
				// The host rule that parks the radiation line above the layer floor: the line is world state,
				// and its clamp touches neither a damage rule nor layer progression.
				typeof(RadiationLineFloorStopPatch),
				// The member's own line activation is suppressed: the layer clock and its limit arrive from the
				// host, so the member's native "the layer ran out" branch must not decide (it lowered the line
				// alone on 2026-11-06). World state, same surface as the clamp above.
				typeof(RadiationLineGuestActivationPatch),
				// The layer-modifier determinism patch lives in the WorldGen namespace, not
				// in Patches (it is a world-generation boundary, not a gameplay hook).
				typeof(LayerModifierApplyPatch),
				// The geyser's liquid type is a world-entity initial condition: its Start
				// re-apply patch is nested in this owner.
				typeof(GeyserStateSync),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Items,
			"Items, inventory, containers, guns and item interaction",
			AdapterCapabilityKind.Required,
			[
				typeof(ItemPatches), typeof(ItemCollisionEnter2DPatch), typeof(BodyItemPatches), typeof(UseItemPatches),
				typeof(ContainerItemPatches), typeof(UtilsCreateDropPatch), typeof(GunStatePatches), typeof(GunFirePatch),
				typeof(HeldItemDirectionPatch), typeof(DynamiteExplodePatch), typeof(PlushScriptCollisionEnter2DPatch),
				typeof(InvButtonBodyPatch), typeof(DoPickupCheckPatch), typeof(PlayerCameraDragPhysicsPatch), typeof(LiquidAffectPatches),
				// The drag/radial/wearable seams carry the remote-inventory release and
				// while-dragging windows: the native release and while-dragging bodies run,
				// the windows capture the mutation calls and field stores they make, and the
				// display-body predicates answer the release branch's guards from the body
				// the inventory ring is showing (the vanilla remote-take path keeps this
				// class Required). R10 (the radial centre) is no longer suppressed: its
				// use/wear calls are captured like every other mutation.
				typeof(PlayerCameraDragUsePatch), typeof(PlayerCameraDragUseCuePatch), typeof(PlayerCameraDragGiveOpenPatch),
				typeof(PlayerCameraUpdateWearablesPatch), typeof(PlayerCameraHandleWhileDraggingPatch), typeof(PlayerCameraRadialActionProbePatch),
				typeof(RemoteBackpackContainerViewportPatch), typeof(NanoTechScannerPatches),
				typeof(RemoteDragMutationPatches.RemoteDragContainerLoadPatch), typeof(RemoteDragMutationPatches.RemoteDragContainerUnloadPatch),
				typeof(RemoteDragMutationPatches.RemoteDragLiquidDrainPatch),
				typeof(RemoteDragMutationPatches.RemoteDragBodyPickUpPatch), typeof(RemoteDragMutationPatches.RemoteDragBodySwapSlotsPatch),
				typeof(RemoteDragMutationPatches.RemoteDragBodyDropItemPatch), typeof(RemoteDragMutationPatches.RemoteDragBodyDropSlotPatch),
				typeof(RemoteDragMutationPatches.RemoteDragBodyDropWearablePatch), typeof(RemoteDragMutationPatches.RemoteDragBodyCombinePatch),
				typeof(RemoteDragMutationPatches.RemoteDragBodyUseItemPatch), typeof(RemoteDragMutationPatches.RemoteDragBodyWearPatch),
				typeof(RemoteDragMutationPatches.RemoteDragBatteryLoadPatch), typeof(RemoteDragMutationPatches.RemoteDragBatteryUnloadPatch),
				typeof(RemoteDragMutationPatches.RemoteDragApplyWoundItemPatch), typeof(RemoteDragMutationPatches.RemoteDragTraderGivePatch),
				typeof(RemoteDragPredicatePatches.RemoteDragHoldingItemPatch), typeof(RemoteDragPredicatePatches.RemoteDragHoldingSlotPatch),
				typeof(RemoteDragPredicatePatches.RemoteDragGetItemPatch), typeof(RemoteDragPredicatePatches.RemoteDragGetWearablePatch),
				typeof(RemoteDragPredicatePatches.RemoteDragPickupCheckPatch), typeof(RemoteDragPredicatePatches.RemoteDragOpenContainerPatch),
				// The consume (drink) chain's divert: WaterContainerItem.Drink swallowed
				// while this client measures a cross-player drink. It belongs to the item
				// interaction surface rather than to the medical one the two limb diverts
				// sit in, because drinking is not a medical treatment.
				typeof(RemoteDrinkPatches),
				// The two native LIMB-ITEM transforms an item goes through on the body the
				// item is used on: the wound-view limb action turning a carried item into the
				// limb's component (PlayerCamera.ApplyWoundItem), and the component's own
				// TakeOff instantiating the item again. They belong to the item surface rather
				// than to the medical one: what they carry is the ITEM's identity across the
				// transform (the id survives both directions), not a treatment.
				typeof(LimbItemTransformPatches.LimbApplyWoundItemPatch),
				typeof(LimbItemTransformPatches.SplintTakeOffPatch),
				typeof(LimbItemTransformPatches.TourniquetTakeOffPatch),
				// The limb component's own registration, guarded so a failed icon registration disables the component instead of
				// throwing from `Update` on every frame (a limb carried across a world boundary can arrive when the wound view's
				// arrays do not hold its limb).
				typeof(LimbComponentStartGuardPatches.SplintStartPatch),
				typeof(LimbComponentStartGuardPatches.TourniquetStartPatch),
				// The host's access rule on the VIEW: the middle value opens a conscious
				// owner's pack view only, so the game's own red slot fill (recoloured
				// without changing canPickUp, whose false answer would drop a slot item
				// on an unconscious-clone path) is the hint, and the drag state remembers
				// whether the gesture started on such a view.
				typeof(ReadOnlyBackpackSlotPatch), typeof(ReadOnlyBackpackDragStartPatch),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Traps,
			"Traps, mines and crystals",
			AdapterCapabilityKind.Required,
			[
				typeof(TrapBioTerminalPatch), typeof(TrapBatteryRechargerPatch), typeof(TrapBarbedFencePatch),
				typeof(TrapBananaSlipPatch), typeof(TrapLifepodButtonPatch), typeof(TrapJumpPadPatch),
				typeof(TrapGrabberPlantPatch), typeof(TrapGeyserPatch), typeof(GeyserFluidPatch), typeof(TrapCoilPatch),
				typeof(TrapCaveTickSpawnerPatch), typeof(TrapShuttleDoorPatch), typeof(TrapSoundCannonPatch),
				typeof(TrapScrapEaterPatch), typeof(TrapMinePressPatch), typeof(TrapSpikeStabberPatch),
				typeof(TrapCactusPatch), typeof(TrapStalactitePatch), typeof(TrapMedStationPatch),
				typeof(TrapBearTrapPatch), typeof(TrapMineExplosionPatch), typeof(TrapTurretPatch),
				typeof(FanTrapPatches), typeof(TechballMotionPatch), typeof(PistonPatches), typeof(LaserDronePatches), typeof(CeilingTurretPatches),
				typeof(TrapCrystalPatch), typeof(MineScriptPatches), typeof(TrapSawbladePatch),
			],
			// The internal crystal types are patched by reflection (no attribute), so their
			// rows are hand-declared in PatchInventory and claimed here by pseudo name.
			[nameof(TrapCrystalPatch) + PatchInventory.DynamicSuffix, nameof(CrystalDrippingPatch) + PatchInventory.DynamicSuffix],
			[],
			[]),
		new(
			AdapterCapabilityIds.Medical,
			"Medical treatment, wounds and the remote medical view",
			AdapterCapabilityKind.Required,
			[
				typeof(LimbStatePatches), typeof(RemoteMedicalPatches), typeof(RemoteShrapnelMinigamePatch),
				typeof(RemoteOtherMedicalMinigamePatch), typeof(BleedParticleWorldBloodPatch), typeof(GroundBloodChunkPatch),
				typeof(RemoteInjectionPatches), typeof(RemoteTopicalPatches),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Character,
			"Body, limb, carry and character presentation",
			AdapterCapabilityKind.Required,
			[
				typeof(BodyPatches), typeof(WearableQueryPatches), typeof(BodyUpdatePatch), typeof(RiderVisualsPatch), typeof(BodyNapPatch), typeof(BodyWorkoutPatch),
				typeof(CarryEncumbrancePatch), typeof(FacialExpressionHeadPatch), typeof(PantSoundPatches), typeof(SettingsKeybindCapturePatch),
				typeof(ModKeybindRowsPatch), typeof(ModKeybindResetPatch), typeof(ModKeybindLabelPatch),
				// The host clone's vitals pass suppressions: camera/audio/vomit/talk/coroutines/ragdoll/terminal
				// side effects of running the game's own stages on a remote body belong to the body domain.
				typeof(HostVitalsSuppressionPatches),
				typeof(TalkerPatch), typeof(SoundPlayPatch), typeof(SoundPlayAudioClipPatch), typeof(BurpSoundPatches),
				typeof(MedicalSoundPatches), typeof(WorldDrinkSoundPatches), typeof(InventoryGestureSoundPatches),
				typeof(BodySoundPatches), typeof(BandageMinigameSoundPatches),
				typeof(AmputationMinigameSoundPatch), typeof(ShrapnelMinigameSoundPatch),
				// The native heal command's extension: it clears the hollow debuff on the LOCAL body, which is
				// the body's own state rather than the console surface the command happens to be typed into.
				typeof(ConsoleScriptHealHollowPatch),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Enemies,
			"Enemies and their attacks",
			AdapterCapabilityKind.Required,
			[
				typeof(EnemyPatches), typeof(EnemyBitePatches), typeof(EnemyTargetingPatches),
				typeof(EnemyProximityPatches), typeof(EnemyItemHitPatch),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Crafting,
			"Recipes, combination and cooking",
			AdapterCapabilityKind.Required,
			[typeof(CraftingPatches), typeof(HeaterCookPatch), typeof(RecipeSpriteFallbackPatch)],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Trading,
			"Trader interaction and the trade menu",
			AdapterCapabilityKind.Required,
			[typeof(TraderPatches), typeof(PlayerCameraHandleTradeMenuPatch)],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Save,
			"The game's save/continue surface",
			AdapterCapabilityKind.Required,
			[typeof(PreRunScriptRefreshSavesPatch), typeof(PreRunScriptToggleSaveMenuPatch),
				typeof(SaveSystemHasSavePatch), typeof(SaveSystemTryLoadGamePatch), typeof(ConsoleSaveAndQuitPatch)],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Tutorial,
			"Tutorial entry and the tutorial claw",
			AdapterCapabilityKind.Required,
			[typeof(TutorialHandlerUpdatePatch), typeof(UtilsCreateTutorialPatch), typeof(PreRunScriptStartTutorialPatch)],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Mods,
			"CUO's mod content surface (custom items, liquids, prefabs, statuses)",
			AdapterCapabilityKind.Optional,
			[
				typeof(ModStatusProjectionPatches), typeof(ModStatusMoodlePatches), typeof(ModItemDropSourcePatches),
				typeof(NativeItemResourcePatches), typeof(FluidCustomLiquidPatches), typeof(UtilsCreateCustomPrefabPatch),
				typeof(CustomItemVisualPatches), typeof(RandomLootLiquidPatch),
			],
			[],
			[],
			[]),
		new(
			AdapterCapabilityIds.Diagnostics,
			"CUO's diagnostic hooks",
			AdapterCapabilityKind.Optional,
			[typeof(PickupFlowDiagnosticsPatch), typeof(ItemUpdateDiagnosticPatch)],
			[],
			[],
			[]),
	];

	private static readonly Lazy<Dictionary<string, string>> PatchClassOwners = new(BuildPatchClassOwners);
	private static readonly Lazy<Dictionary<string, string>> DynamicClassOwners = new(BuildDynamicClassOwners);

	internal static IReadOnlyList<AdapterCapabilityDefinition> All => Declared;

	/// <summary>The patch containers one capability owns, or an empty list for an unknown id — the stage-3 install unit.</summary>
	internal static IReadOnlyList<Type> ClassesOf(string capabilityId) =>
		Declared.FirstOrDefault(definition => string.Equals(definition.Id, capabilityId, StringComparison.Ordinal)) is { } definition
			? [.. PatchClassesOf(definition)]
			: [];

	/// <summary>The optional capability ids, in declaration order: these are the ids a configuration may turn off as a unit.</summary>
	internal static IReadOnlyList<string> OptionalCapabilityIds =>
		[.. Declared.Where(definition => definition.Kind == AdapterCapabilityKind.Optional).Select(definition => definition.Id)];

	/// <summary>The type list <c>ProbeGame</c> reads — declared here so the probe and the report cannot disagree.</summary>
	internal static IReadOnlyList<Type> GameProbeTypes =>
		Declared.Single(definition => definition.Id == AdapterCapabilityIds.Session).GameTypes;

	/// <summary>The capability owning a patch class, by full name; null when nothing claims it (reported, never hidden).</summary>
	internal static string? OwnerOfPatchClass(string patchClassType) =>
		PatchClassOwners.Value.TryGetValue(patchClassType, out var id) ? id : null;

	/// <summary>
	/// Stage 2's install rule: a missing hook refuses the session only when its
	/// owning capability is REQUIRED — an OPTIONAL capability's failure installs
	/// it as off and the rest keeps running. A class no capability claims keeps
	/// the all-or-nothing rule: a catalog gap is a bug, not a degradation.
	/// </summary>
	internal static bool IsRequiredOwner(string patchClassType)
	{
		var owner = OwnerOfPatchClass(patchClassType);
		if (owner is null)
		{
			return true;
		}

		var definition = Find(owner);
		return definition is null || definition.Kind != AdapterCapabilityKind.Optional;
	}

	/// <summary>The capability owning a hand-declared dynamic contract row, by pseudo patch-class name.</summary>
	internal static string? OwnerOfDynamicPatchClass(string dynamicPatchClass) =>
		DynamicClassOwners.Value.TryGetValue(dynamicPatchClass, out var id) ? id : null;

	/// <summary>The owning capability's player-facing title for a patch class, or null when nothing claims it.</summary>
	internal static string? TitleOfPatchClass(string patchClassType)
	{
		var owner = OwnerOfPatchClass(patchClassType);
		return owner is null ? null : Find(owner)?.Title;
	}

	/// <summary>Every <c>[HarmonyPatch]</c> class a definition owns, nested patch classes included.</summary>
	internal static IEnumerable<Type> PatchClassesOf(AdapterCapabilityDefinition definition) =>
		definition.PatchOwners.SelectMany(Expand);

	/// <summary>The capability definition with this id, or null — the ids are asserted unique by the catalog gate.</summary>
	internal static AdapterCapabilityDefinition? Find(string id) =>
		Declared.FirstOrDefault(definition => definition.Id == id);

	private static IEnumerable<Type> Expand(Type owner)
	{
		if (owner.GetCustomAttribute<HarmonyPatch>() is not null)
		{
			yield return owner;
		}

		foreach (var nested in owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
		{
			foreach (var patchClass in Expand(nested))
			{
				yield return patchClass;
			}
		}
	}

	private static Dictionary<string, string> BuildPatchClassOwners()
	{
		var owners = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var definition in Declared)
		{
			foreach (var patchClass in PatchClassesOf(definition))
			{
				// A duplicate claim is a catalog bug the totality gate fails on (every
				// patch class is claimed exactly once), so the runtime keeps the FIRST
				// declaration deterministically instead of a silent last-wins.
				var key = patchClass.FullName ?? patchClass.Name;
				if (!owners.ContainsKey(key))
				{
					owners.Add(key, definition.Id);
				}
			}
		}

		return owners;
	}

	private static Dictionary<string, string> BuildDynamicClassOwners()
	{
		var owners = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var definition in Declared)
		{
			foreach (var dynamicPatchClass in definition.DynamicPatchClasses)
			{
				if (!owners.ContainsKey(dynamicPatchClass))
				{
					owners.Add(dynamicPatchClass, definition.Id);
				}
			}
		}

		return owners;
	}
}

