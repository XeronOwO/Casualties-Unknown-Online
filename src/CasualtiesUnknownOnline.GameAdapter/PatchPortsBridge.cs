using System;
using System.Collections;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Steam;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// The per-domain patch ports the frozen aggregate deliberately does not carry: the fluid domain's
/// tick/drink/custom-liquid surface, the layer advance's delegation, the end-of-layer panel's close,
/// the save cut's panel entry, the drag-use cue, the item category's data anchor and refusal report,
/// the wear placement's refusal report, and the spectator mode's death-screen entry.
///
/// Extracted from <see cref="GameAdapterBridge"/> as the architecture watchlist's named seam; the
/// aggregate keeps the frozen <see cref="IPatchBridge"/> surface, and <see cref="PatchBridge"/>
/// resolves each port by casting this object. Most members are narrow forwards; the native-console
/// operations preserve its own log and recall path while forwarding command execution to Runtime.
/// </summary>
internal sealed class PatchPortsBridge(GameAdapterDomains domains, SteamService steam, ILocalizationService localization) : IFluidPatchPort, INativeConsolePatchPort, ILayerAdvancePatchPort, IItemCategoryPatchPort, IWearablePatchPort, IDragUseCuePatchPort, ISpectatorPatchPort, ISaveCutPatchPort, ILayerPanelPatchPort, ICharacterUnlockPatchPort, IRunEndingPatchPort, IWorldItemSimulationPatchPort, IMovingHazardPatchPort, IGroundGlassPatchPort, IScrapEaterPatchPort, IBatteryChargerPatchPort, ILaserDronePatchPort, ICeilingTurretPatchPort, ISteamCallbackPatchPort, IEnemyCombatPatchPort, IPlayerCombatPatchPort
{
	public Character.PlayerCombatSync PlayerCombat => domains.PlayerCombatSync;

	public void ShowCommandHint()
	{
		if (ConsoleScript.instance != null)
		{
			Traverse.Create(ConsoleScript.instance).Method("LogToConsole", localization.T("console.native_hint")).GetValue();
		}
	}

	public void ShowAchievementWarning() => domains.ConsoleInput.ShowAchievementWarning();

	public bool ShouldRunNativeLocalCommand(string commandName, bool isConfiguredNativeAlias) => domains.ConsoleInput.ShouldRunNativeLocalCommand(commandName, isConfiguredNativeAlias);

	public void RouteConsoleCommand(ConsoleScript instance, string[] args, bool addToLog)
	{
		var dispatched = domains.ConsoleInput.Execute(args);
		if (dispatched && string.Equals(args[0], "clear", StringComparison.OrdinalIgnoreCase))
		{
			instance.logs = [];
			instance.logText.text = string.Empty;
		}

		if (addToLog)
		{
			Traverse.Create(instance).Method("AddCommandToLogAndClearInput").GetValue();
		}
	}

	public bool RedirectEnding(WorldGeneration scene, RunEnding candidate, ref IEnumerator result) => domains.EndingPlayback.Redirect(scene, candidate, ref result);

	public bool BeforeEscape(EndLabScript lab) => domains.Story.BeforeEscape(lab);
	public bool BlockLabItemUsage(bool native) => domains.Story.BlockItemUsage(native);
	public float LabDoorDistance(float distance) => domains.Story.DoorDistance(distance);
	public IEnumerator WaitForStory(int type, IEnumerator native) => domains.Story.Receipt(type, native);
	public void ObserveStoryNote(WorldGeneration scene, ScrollableText note) => domains.Story.ObserveNote(scene, note);
	public bool RetainStoryNote(ScrollableText note, string text) => domains.Story.RetainNote(note, text);

	public bool BeforeLabGuardSpawn(GuardSpawner door) => domains.LabGuardDoors.BeforeNativeSpawn(door);

	public float LabGuardDoorRenderProgress(GuardSpawner door) => domains.LabGuardDoors.OpenProgressForRendering(door);

	public void UpdateEnding(WorldGeneration scene) => domains.EndingPlayback.Update(scene);

	public bool HandleEndingDescent(WorldGeneration scene) => domains.EndingPlayback.HandleDescent(scene);
	public bool HandleMercenaryScanner(Body body, Item item) => domains.MercenaryRun.Handle(body, item);

	public bool UpdateCore(Item item, CustomItemBehaviour behavior) => domains.HazardPulse.Update(item, behavior);

	public void ReportCorePulse(Item item) => domains.HazardPulse.Report(item);

	public void ReportNativeBlast(Item? bag, Vector2 position) => domains.HazardPulse.ReportBlast(bag, position);

	public bool HasRemoteViewer(Vector2 position) => domains.WorldItemSimulation.HasRemoteViewer(position);

	public bool ShouldSimulate(Item item) => domains.WorldItemSimulation.ShouldSimulate(item);

	public void ReportWorldItemHit(Item item) => domains.WorldItemSimulation.ReportWorldItemHit(item);

	public bool BeforeTechballUpdate(TechballScript capsule) => domains.HazardMotion.BeforeUpdate(capsule);

	public void AfterTechballUpdate(TechballScript capsule, float bounceVolume) => domains.HazardMotion.AfterUpdate(capsule, bounceVolume);

	public void OnFanStarted(FanTrap fan) => domains.FanBlades.OnStarted(fan);

	public void OnFanUpdate(FanTrap fan) => domains.HazardMotion.Update(fan);

	public void OnGroundGlassConsumed(BuildingEntity entity) => domains.EntitySpawnSync.OnGroundGlassConsumed(entity);

	public bool HandleFanBladeBreak(FanTrap fan, int bladeIndex) => domains.FanBlades.HandleBreak(fan, bladeIndex);

	public bool HandleScrapPayment(ScrapEaterScript eater) => domains.ScrapEater.HandleUse(eater);

	public void OnScrapEaterStarted(ScrapEaterScript eater) => domains.ScrapEater.OnStarted(eater);

	public void OnBatteryChargerStarted(BatteryRecharger charger) => domains.BatteryCharger.OnStarted(charger);

	public bool HandleBatteryInsert(BatteryRecharger charger) => domains.BatteryCharger.HandleUse(charger);

	public void ReconcileBatterySlots(BatteryRecharger charger) => domains.BatteryCharger.Reconcile(charger);

	public void RecordBatteryCharge(BatteryRecharger charger) => domains.BatteryCharger.RecordCharge(charger);

	public void RecordDeviceBattery(Item device) => domains.CarriedInventoryReporter.RecordDeviceBattery(device, domains.ItemKernel);

	public Vector3? ResolveSpiderTarget(Vector2 origin, float radius, Vector3? nativeHit) =>
		domains.EnemyCombat.ResolveSpiderTarget(origin, radius, nativeHit);
	public void OnSpiderChase(SpiderHandler spider) => domains.EnemyCombat.OnSpiderChase(spider);
	public float ItemContactDistance(Vector2 origin, float localDistance) => domains.EnemyCombat.ItemContactDistance(origin, localDistance);
	public void OnEnemyBite(Limb limb) => domains.EnemySync.ReportEnemyBite(limb);
	public (Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveGuardAim(GuardScript guard) =>
		domains.EnemyCombat.ResolveGuardAim(guard);
	public void OnGuardAction(GuardScript guard, FireInfo? shot) => domains.EnemyCombat.OnGuardAction(guard, shot);
	public void OnCrystalEnemyBodyResolved(CrystalEnemy enemy, ref Body body) => domains.EnemyCombat.ResolveCrystalTargetBody(enemy, ref body);
	public object? OnCrystalLungeBegin(CrystalEnemy enemy) => domains.EnemyCombat.OnCrystalLungeBegin(enemy);
	public void OnCrystalLungeEnd(object? state) => domains.EnemyCombat.OnCrystalLungeEnd(state);

	public Vector3? SelectLaserDroneTarget(Vector3 dronePosition, Vector3 localPosition, float range) =>
		domains.EnemyCombat.SelectTargetPosition(dronePosition, localPosition, range);
	public (Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveCeilingTurretAim(CeilingTurret turret) =>
		domains.EnemyCombat.ResolveCeilingTurretAim(turret);
	public void BroadcastCeilingTurretShot(FireInfo shot) =>
		domains.WorldEventSync.BroadcastCeilingTurretShot(CeilingTurretPatches.DescribeShot(shot));
	public bool OwnsSteamCallbackPump => steam.IsInitialized;

	// ===== Character picker =====

	public bool InSession => domains.CharacterUnlock.InSession;

	public void ApplyPicker(PreRunScript pre) => domains.CharacterUnlock.ApplyPicker(pre);

	public bool SuppressWinWrite() => domains.CharacterUnlock.SuppressWinWrite();
	// ===== Fluid =====

	public void OnFluidFixedUpdate() => domains.FluidSync.OnFluidFixedUpdate();

	public void OnFluidDrinkReported(Vector2Int pos, byte liquid) => domains.FluidSync.OnDrinkReported(pos, liquid);

	public bool TryRenderCustomLiquids(FluidManager manager) =>
		domains.LiquidTileRender.TryRender(manager);

	public bool TryGetCustomLiquidColor(byte worldByte, out Color color) =>
		domains.LiquidTileContent.TryGetDisplayColor(worldByte, out color);

	public bool TryGetCustomWaterInfo(byte worldByte, out float buoyancy, out float drag, out int type) =>
		domains.LiquidTileContent.TryGetWaterInfo(worldByte, out buoyancy, out drag, out type);

	public bool TryGetCustomLiquidName(byte worldByte, out string name, out string description) =>
		domains.LiquidTileContent.TryGetDisplayName(worldByte, out name, out description);

	public bool TryDrinkCustomLiquid(FluidManager fluid, Vector2Int pos, Body body) =>
		domains.LiquidTileDrink.TryDrink(fluid, pos, body);

	public void ApplyLiquidTileBodyTouch(Body body) =>
		domains.LiquidTileBodyTouch.Apply(body);

	// ===== Layer advance =====

	public bool TryDelegateLocalAdvance() => domains.LayerAdvance.TryDelegateLocalAdvance();

	public bool CanTickOrdinaryPod() => domains.LayerAdvance.CanTickOrdinaryPod();

	public bool HandleOrdinaryPodRepair(DrillPod pod) => domains.DrillPodRepair.HandleUse(pod);

	public void OnOrdinaryPodBuildingStarted(BuildingEntity building) => domains.DrillPodRepair.OnBuildingStarted(building);

	public bool SuppressLocalPodDescent(DrillPod pod) => domains.LayerAdvance.SuppressLocalPodDescent(pod);

	public bool AllowCargoPodUse(CargoDrillPod pod) => domains.LayerAdvance.AllowCargoPodUse(pod);

	public bool MayStartLocalHeart(Body body) => !domains.Session.SessionActive || domains.Session.Role == SessionRole.None
		|| (!domains.CharacterDataSync.RestorePending && body.alive && !body.hasCargo);

	/// <summary>A local descent that is NOT suppressed: on the host of a live session it is the shared edge every member follows, and the presentation window opens with it.</summary>
	public void OnHostDescent(bool twice)
	{
		domains.Run.OnHostDescentStarted();
		domains.LayerAdvance.OnHostDescent(twice);
	}

	// ===== End-of-layer panel =====

	public bool ControlsLayerPanelVisibility => domains.LayerPanel.ControlsVisibility;
	public bool CanContinueFromLayerPanel(bool localBodyAtFloor) => domains.LayerPanel.CanContinue(localBodyAtFloor);

	/// <summary>
	/// The end-of-layer panel's "Save and exit" takes CUO's own cut instead of the game's native save (the user's
	/// 2026-10-24 ruling: the native save is meaningless to CUO). The panel's entry is REPLACED, so the native body
	/// must not run at all — it would write `save.sv`, advance the depth without generating and leave the world in one
	/// go, none of which CUO wants. The cut itself is the DEFERRED menu return the game's own leave already uses: the
	/// request is recorded here and `SaveCutSeam` takes the cut at the pump's frame-end seam and only then leaves, so a
	/// cut can never read a half-left world (an inline "arm then leave" was read on the machine: the seam found no
	/// world to cut because the leave had already happened).
	/// </summary>
	public bool TakeWorldCutInsteadOfTheNativeSave()
	{
		if (WorldGeneration.world == null) // Unity object — ==
		{
			return false;
		}

		domains.MenuReturn.Request(domains.Session.Role, RunMenuReturnOrigin.PlayerLeave, inWorld: true);
		domains.Log.LogInformation("[LayerChoice] save-and-exit records the deferred menu return: the seam takes the CUO cut and then leaves, so the native save is never written.");
		return true;
	}

	// ===== Drag-use cue =====

	public void UpdateDragUseCue(Item? dragItem, List<RaycastResult> uiCasts) => domains.DragUseCue.Update(dragItem, uiCasts);

	// ===== Item category =====

	/// <summary>The item category's data anchor, forwarded from the Runtime's own item data: the static patches read it here, the shared classifiers read it through <c>StandingItems</c>.</summary>
	public bool IsWorldItemRegistered(ulong itemId) => domains.Items.IsWorldItemRegistered(itemId);

	/// <summary>The refusal half of the same port: the pickup gate refused a local gesture because its target is a standing item object.</summary>
	public void ReportStandingItemGestureRefused(Item item, string source) =>
		domains.Log.LogWarning("[StandingItem] {Type} (id {ItemId}) refused by {Source} — a standing item object is another member's carried item and is never reachable by a local gesture.",
			item.id, item.GetComponent<ItemInstanceId>()?.Id ?? 0, source);

	// ===== Wear placement =====

	/// <summary>The wear placement port's one report: a read of or gesture on a wearable whose declared limb this body does not carry was refused — the null the game's own wear family dereferences (<c>Body.cs:1493-1494</c>, <c>:1541</c>, <c>:1558</c>, <c>:1575</c>).</summary>
	public void ReportWearPlacementRefused(string itemId, string limbName) =>
		domains.Log.LogWarning("[Wear] refused: item {Item} declares wear limb '{Limb}', which no limb of this body carries — the game's own placement would dereference the missing limb (Body.cs:1493-1494, :1541, :1558, :1575).",
			itemId, limbName);

	// ===== Spectator =====

	/// <summary>The death receipt's menu button (the ruling's second entrance): a dead player on the receipt enters
	/// the spectator mode instead of the menu load that follows the click.</summary>
	public bool TryEnterFromDeathScreen()
	{
		// The frame pump also calls ToMainMenu after the host ends the run. By then the
		// receipt can be on screen, but a recorded menu return must execute the scene load.
		if (domains.MenuReturn.IsReplayingLeave)
		{
			return false;
		}

		var camera = PlayerCamera.main;
		if (camera == null || camera.body == null)
		{
			return false;
		}

		return (camera.body.alive || camera.didDeathScreen) && domains.Spectator.TryWatchFromReceipt();
	}
}
