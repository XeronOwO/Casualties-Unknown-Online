using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// The patch-bridge port gate (<c>done/patch-bridge-domain-ports.md</c>): the
/// aggregate is frozen, and a domain's patch surface lives in its own port.
///
/// <para>
/// IPatchBridge is the one seam every <c>[HarmonyPatch]</c> class reads, so it is
/// the wall this gate keeps from widening. Its census is pinned member by
/// member — a member ADDED to it, and equally one removed without moving to a
/// port, fails here. The same pin covers the aggregate's composition (the four
/// earlier patch seams), every seam interface's own census, the one
/// implementation (<c>GameAdapterBridge</c>): its composition, its public
/// surface, which must be exactly the members of the seams it serves, and its
/// non-public implementation members; and the static seam's accessors, one per
/// port.
/// </para>
///
/// <para>
/// The direction is enforced by the COMPILER, not by this gate: the aggregate
/// neither declares nor composes the fluid port's members, so a
/// patch written against IPatchBridge cannot reach the fluid domain at all —
/// <see cref="ThePort_IsNotReachableThroughTheAggregate"/> states that fact.
/// This gate reads SOURCE (Roslyn), so it runs in the fast suite without the
/// game assemblies; the compiled artifact is covered by
/// <c>CasualtiesUnknownOnline.Tests/Patching/PatchBridgePortContractTests</c>.
/// </para>
///
/// <para>
/// Reach, stated rather than implied: the census reads the members of each
/// named file's single top-level type — methods, properties, events, indexers
/// and fields, a field contributing each declarator. Constructors (including a
/// primary constructor, which is not a member node), operators, destructors and
/// nested types are not seam surface and are deliberately not counted. A new
/// FILE declaring part of a pinned type is out of reach; neither type is
/// <c>partial</c> today.
/// </para>
/// </summary>
public class PatchBridgePortShapeGateTests
{
	private const string AdapterDir = "src/CasualtiesUnknownOnline.GameAdapter/";

	private const string AggregateFile = AdapterDir + "IPatchBridge.cs";

	private const string BridgeFile = AdapterDir + "GameAdapterBridge.cs";

	private const string SeamFile = AdapterDir + "PatchBridge.cs";

	private const string PortsBridgeFile = AdapterDir + "PatchPortsBridge.cs";

	/// <summary>The frozen aggregate: every member IPatchBridge may declare. Adding one, or removing one without a port to carry it, fails the census.</summary>
	private static readonly string[] AggregateMembers =
	[
		"ApplyBodyCirculationPostfix",
		"ApplyBodyCirculationPrefix",
		"ApplyBodyStatusProjection",
		"ApplyLimbStatusProjection",
		"ApplyModMoodles",
		"Carriage",
		"DeferLifePodShake",
		"DeferLifePodSound",
		"EnsureGuestWorldParams",
		"HasRestorableWorld",
		"IsHeaterCookAuthority",
		"IsHostMode",
		"IsInGateWindow",
		"IsReplayingLifePodSound",
		"IsSessionActive",
		"IsWaitingForReady",
		"IsWorldGenIsolated",
		"ModContent",
		"OnArmSwing",
		"OnAttackAnim",
		"OnBrokenItemUpdate",
		"OnBuildingEntityDamaged",
		"OnBuildingEntityDestroyed",
		"OnBuildingEntityOpened",
		"OnCharacterLandingVisual",
		"OnCharacterRagdoll",
		"OnCharacterSound",
		"OnCombineBegin",
		"OnCombineEnd",
		"OnContainerUnloadedAll",
		"OnCraftBegin",
		"OnCraftEnd",
		"OnDarkenSkipped",
		"OnDragReleasedToWorld",
		"OnDynamiteExploded",
		"OnEarthquakeStarted",
		"OnElderHorrorDefeat",
		"OnElderHorrorTick",
		"OnEntityInstantiated",
		"OnGrabberGrabbed",
		"OnGuestStartAttempt",
		"OnGunStateChanged",
		"OnHeaterCookBegin",
		"OnHeaterCookCaptureFailed",
		"OnHeaterCookCompleted",
		"OnHostContinueRequested",
		"OnInventoryChanged",
		"OnItemAppliedToLimb",
		"OnItemDestroyed",
		"OnItemDropped",
		"OnItemInstantiated",
		"OnItemLoadedIntoContainer",
		"OnItemPickedUp",
		"OnItemPickupStart",
		"OnItemThrown",
		"OnItemUnloadedFromContainer",
		"OnItemUsed",
		"OnItemWorn",
		"OnLimbComponentTakeOffBegin",
		"OnLimbComponentTakeOffEnd",
		"OnLimbStateEvent",
		"OnLiquidTransferFinished",
		"OnLocalTimeScaleChanged",
		"OnNativeSaveSlot",
		"OnNonAuthoritativeItemImpactSuppressed",
		"OnPickUpResult",
		"OnPickupCheckFailed",
		"OnSceneLoadBegin",
		"OnSlotMoved",
		"OnSpeechReported",
		"OnTimeScaleSetRequested",
		"OnTraderActionReported",
		"OnTraderSwing",
		"OnTrapTriggered",
		"OnWorldBloodSpawn",
		"OnWorldItemImpact",
		"OnWorldJoinRequested",
		"OnXalorisSepticTick",
		"RadiationLineCeiling",
		"RadiationLineGuestTimeGone",
		"ResetGenStreamToBaseline",
		"SessionSurface",
		"ShouldApplyQuakeBreak",
		"ShouldSuppressDestroy",
		"TryAdoptLimbRemovalItem",
		"TryDeferMenuReturn",
		"TryDeferStartGateAlert",
		"TryHandleDraggedItemUseOnRemote",
			"WorldGen",
];

	/// <summary>
	/// The seam portfolio. <c>Composed</c> marks the interfaces IPatchBridge
	/// itself inherits (the four earlier splits); every entry's census is pinned,
	/// so a member added to any seam is a red until it is reviewed here.
	/// </summary>
	private static readonly (string Interface, string File, bool Composed, string[] Members)[] Seams =
	[
		("ICharacterUnlockPatchPort", AdapterDir + "ICharacterUnlockPatchPort.cs", false,
		[
			"ApplyPicker",
			"InSession",
			"SuppressWinWrite",
		]),
		("IRemoteBackpackPatchBridge", AdapterDir + "IRemoteBackpackPatchBridge.cs", true,
		[
			"UpdateTeammateWheel",
			"ReleaseTeammateWheel",
			"EmitRemoteDragIntents",
			"EmitRemoteWhileDraggingFrame",
			"IsInventoryItemReserved",
			"LocalSteamId",
			"ReportLocalFavouriteMark",
			"ReportLocalReleaseOntoProxy",
			"ReportProxyNotOperable",
			"ReportRemoteDragUnresolved",
			"ReportRemoteGestureNotCarried",
		]),
		("IRemoteMedicalPatchBridge", AdapterDir + "IRemoteMedicalPatchBridge.cs", true,
		[
			"MeasureRemoteDrinkDose",
			"MeasureRemoteTopicalDose",
			"ReportRemoteMedicalHeartbeatSuppressed",
			"TryDivertRemoteDrink",
			"TryDivertRemoteInjection",
			"TryDivertRemoteTopicalApply",
			"TryHandleRemoteMedicalLimbUse",
			"TryStartRemoteShrapnelSpecial",
			"TryStartRemoteWoundSpecial",
		]),
		("ICarriagePatchBridge", AdapterDir + "ICarriagePatchBridge.cs", true,
		[
			"GetCarriedEncumbrance",
			"IsLocalCarrier",
			"OnLocalCarrierBodyUpdated",
		]),
		("ISessionSurfacePatchBridge", AdapterDir + "ISessionSurfacePatchBridge.cs", true,
		[
			"IsNonModalEscapeSurfaceOpen",
			"IsOnlineUiModalOpen",
		]),
		("IModContentPatchBridge", AdapterDir + "IModContentPatchBridge.cs", false,
		[
			"ApplyCustomBuildingInstanceHooks",
			"NaturalLootLiquids",
			"TryGetCustomBlockInfo",
			"TryGetModDropSourceCategory",
			"TryResolveBuildingTemplate",
			"TryResolveItemTemplate",
		]),
		("IFluidPatchPort", AdapterDir + "IFluidPatchPort.cs", false,
		[
			"ApplyLiquidTileBodyTouch",
			"OnFluidDrinkReported",
			"OnFluidFixedUpdate",
			"TryDrinkCustomLiquid",
			"TryGetCustomLiquidColor",
			"TryGetCustomLiquidName",
			"TryGetCustomWaterInfo",
			"TryRenderCustomLiquids",
		]),
		("ILayerAdvancePatchPort", AdapterDir + "ILayerAdvancePatchPort.cs", false,
		[
			"AllowCargoPodUse",
			"CanTickOrdinaryPod",
			"HandleOrdinaryPodRepair",
			"MayStartLocalHeart",
			"OnHostDescent",
			"OnOrdinaryPodBuildingStarted",
			"SuppressLocalPodDescent",
			"TryDelegateLocalAdvance",
		]),
		("IItemCategoryPatchPort", AdapterDir + "IItemCategoryPatchPort.cs", false,
		[
			"IsWorldItemRegistered",
			"ReportStandingItemGestureRefused",
		]),
		("IWearablePatchPort", AdapterDir + "IWearablePatchPort.cs", false,
		[
			"ReportWearPlacementRefused",
		]),
		("INativeConsolePatchPort", AdapterDir + "INativeConsolePatchPort.cs", false,
		[
			"ShowCommandHint",
			"ShowAchievementWarning",
			"ShouldRunNativeLocalCommand",
			"RouteConsoleCommand",
		]),
		("IDragUseCuePatchPort", AdapterDir + "IDragUseCuePatchPort.cs", false,
		[
			"UpdateDragUseCue",
		]),
		("ISpectatorPatchPort", AdapterDir + "ISpectatorPatchPort.cs", false,
		[
			"TryEnterFromDeathScreen",
		]),
		("ISaveCutPatchPort", AdapterDir + "ISaveCutPatchPort.cs", false,
		[
			"TakeWorldCutInsteadOfTheNativeSave",
		]),
		("ILayerPanelPatchPort", AdapterDir + "ILayerPanelPatchPort.cs", false,
		[
			"ControlsLayerPanelVisibility",
			"CanContinueFromLayerPanel",
		]),
		("IRunEndingPatchPort", AdapterDir + "IRunEndingPatchPort.cs", false,
		[
			"BeforeEscape",
			"BeforeLabGuardSpawn",
			"BlockLabItemUsage",
			"HandleEndingDescent",
			"HandleMercenaryScanner",
			"LabDoorDistance",
			"LabGuardDoorRenderProgress",
			"ObserveStoryNote",
			"RedirectEnding",
			"RetainStoryNote",
			"UpdateEnding",
			"WaitForStory",
		]),
		("IWorldItemSimulationPatchPort", AdapterDir + "IWorldItemSimulationPatchPort.cs", false,
		[
			"UpdateCore",
			"ReportCorePulse",
			"ReportNativeBlast",
			"HasRemoteViewer",
			"ReportWorldItemHit",
			"ShouldSimulate",
		]),
		("IMovingHazardPatchPort", AdapterDir + "IMovingHazardPatchPort.cs", false,
		[
			"AfterTechballUpdate",
			"BeforeTechballUpdate",
			"HandleFanBladeBreak",
			"OnFanStarted",
			"OnFanUpdate",
		]),
		("IGroundGlassPatchPort", AdapterDir + "IGroundGlassPatchPort.cs", false,
		[
			"OnGroundGlassConsumed",
		]),
		("IScrapEaterPatchPort", AdapterDir + "IScrapEaterPatchPort.cs", false,
		[
			"HandleScrapPayment",
			"OnScrapEaterStarted",
		]),
		("IBatteryChargerPatchPort", AdapterDir + "IBatteryChargerPatchPort.cs", false,
		[
			"HandleBatteryInsert",
			"OnBatteryChargerStarted",
			"ReconcileBatterySlots",
			"RecordBatteryCharge",
			"RecordDeviceBattery",
		]),
		("ILaserDronePatchPort", AdapterDir + "ILaserDronePatchPort.cs", false, ["SelectLaserDroneTarget"]),
		("IPlayerCombatPatchPort", AdapterDir + "IPlayerCombatPatchPort.cs", false, ["PlayerCombat"]),
		("IEnemyCombatPatchPort", AdapterDir + "IEnemyCombatPatchPort.cs", false,
			["ResolveSpiderTarget", "OnSpiderChase", "ItemContactDistance", "OnEnemyBite", "ResolveGuardAim", "OnGuardAction", "OnCrystalEnemyBodyResolved", "OnCrystalLungeBegin", "OnCrystalLungeEnd"]),
		("ICeilingTurretPatchPort", AdapterDir + "ICeilingTurretPatchPort.cs", false,
			["BroadcastCeilingTurretShot", "ResolveCeilingTurretAim"]),
		("ISteamCallbackPatchPort", AdapterDir + "ISteamCallbackPatchPort.cs", false, ["OwnsSteamCallbackPump"]),
		("ISleepPatchPort", AdapterDir + "ISleepPatchPort.cs", false, ["AllowsRiderNap", "EnergyRecoveryRate"]),
		("IWorldGenPatchBridge", AdapterDir + "IWorldGenPatchBridge.cs", false,
		[
			"OnBlockDamaged",
			"OnBlockSet",
			"OnCustomBuildingWorldGeneration",
			"OnCustomItemWorldGeneration",
			"OnCustomLiquidWorldGeneration",
			"OnCustomTileBroken",
			"OnCustomTileOreGeneration",
			"OnWorldGenerate",
			"OnWorldGenerated",
			"PollModifierDraw",
			"ResolveModifierDraw",
			"RestoringCharacter",
			"WrapLayerDescription",
			"WrapStructureWorldGen",
		]),
	];

	/// <summary>What the one implementation adds to the seams: its domain handles, the ports object and its accessor, and the one private helper. No other non-public member may appear.</summary>
	private static readonly string[] BridgeImplementationMembers =
	[
		"Ports",
		"_carriage",
		"_modContent",
		"_ports",
		"_remoteMedicalOps",
		"_remoteDragIntents",
		"_worldGen",
	];

	/// <summary>The static seam's whole census: the one field holding the bound bridge, and the accessors — the aggregate's plus one per port-shaped seam. A new accessor is a new door and is a red.</summary>
	private static readonly string[] SeamMembers =
	[
		"Bind",
		"CeilingTurret",
		"CharacterUnlock",
		"ConsoleInput",
		"DragUseCue",
		"Ending",
		"EnemyCombat",
		"PlayerCombat",
		"MovingHazards",
		"GroundGlass",
		"Fluid",
		"Impl",
		"ItemCategory",
		"LayerAdvance",
		"LayerPanel",
		"LaserDrone",
		"ModContent",
		"SaveCut",
		"ScrapEater",
		"BatteryCharger",
		"SessionSurface",
		"Sleep",
		"Spectator",
		"SteamCallbacks",
		"Unbind",
		"Wearable",
		"WorldGen",
		"WorldItemSimulation",
		"_bound",
		"_ports",
		"_sleep",
	];

	/// <summary>The aggregate census floor — a pin emptied alongside its source would otherwise pass by checking nothing.</summary>
	private const int AggregateFloor = 81;

	/// <summary>
	/// The composed seams' floor, for the same reason. It moved from 20 to 10
	/// when the remote-inventory rework (decision 218) deleted the fourteen
	/// gesture-per-operation members of <c>IRemoteBackpackPatchBridge</c>: the
	/// mechanism they served — CUO classifying the release into an operation
	/// enum — no longer exists, and the four members that replaced them are the
	/// whole surface the patches read. The floor stays a floor: a seam emptied
	/// alongside its pin still fails here.
	/// </summary>
	private const int ComposedSeamFloor = 10;

	/// <summary>
	/// The port-shaped seams the ONE implementation serves itself. A port served
	/// through a delegate object instead (<c>IModContentPatchBridge</c>, held by
	/// <c>GameAdapterBridge</c> as <c>_modContent</c>) contributes no member to the
	/// class's own surface, so the two pins below are stated against this list
	/// rather than against every uncomposed seam.
	/// </summary>
	private static readonly string[] BridgePorts =
	[
		"ICharacterUnlockPatchPort",
		"IFluidPatchPort",
		"ILayerAdvancePatchPort",
		"IItemCategoryPatchPort",
		"IWearablePatchPort",
		"INativeConsolePatchPort",
		"IDragUseCuePatchPort",
		"ISpectatorPatchPort",
		"ISaveCutPatchPort",
		"ILayerPanelPatchPort",
		"IRunEndingPatchPort",
		"IWorldItemSimulationPatchPort",
		"IMovingHazardPatchPort",
		"IGroundGlassPatchPort",
		"IScrapEaterPatchPort",
		"IBatteryChargerPatchPort",
		"ILaserDronePatchPort",
		"IEnemyCombatPatchPort",
		"IPlayerCombatPatchPort",
		"ICeilingTurretPatchPort",
		"ISteamCallbackPatchPort",
	];

	public static IEnumerable<object[]> SeamCensus() =>
		Seams.Select(seam => new object[] { seam.Interface, seam.File, Census(seam.Members) });

	[Fact]
	public void Aggregate_DeclaresExactlyTheFrozenCensus()
	{
		Assert.True(
			AggregateMembers.Length >= AggregateFloor,
			$"the pinned aggregate census holds only {AggregateMembers.Length} member(s) — the pin was emptied, not the interface");

		Assert.Equal(Census(AggregateMembers), Census(DeclaredMembers(AggregateFile)));
	}

	[Fact]
	public void Aggregate_ComposesExactlyThePinnedSeams()
	{
		var composed = Seams.Where(seam => seam.Composed).ToArray();
		Assert.True(
			composed.Sum(seam => seam.Members.Length) >= ComposedSeamFloor,
			$"the pinned composed census holds only {composed.Sum(seam => seam.Members.Length)} member(s) — the pin was emptied, not the interfaces");

		Assert.Equal(
			Census(composed.Select(seam => seam.Interface)),
			Census(BaseList(AggregateFile)));
	}

	[Theory]
	[MemberData(nameof(SeamCensus))]
	public void Seam_DeclaresExactlyItsPinnedMembers(string name, string file, string expected)
	{
		var actual = Census(DeclaredMembers(file));
		Assert.True(
			string.Equals(expected, actual, StringComparison.Ordinal),
			$"{name} ({file}) declares: {actual}{Environment.NewLine}pinned: {expected}");
	}

	/// <summary>
	/// The migration's guard: a port is not a rename of the aggregate. Every
	/// port-shaped seam (the seams the aggregate does NOT compose) must declare no
	/// member the aggregate declares — otherwise the port would be the whole
	/// interface under a new name and the split would be cosmetic.
	/// </summary>
	[Fact]
	public void ThePort_IsNotReachableThroughTheAggregate()
	{
		var aggregate = DeclaredMembers(AggregateFile);
		var reachable = Seams
			.Where(seam => !seam.Composed)
			.SelectMany(seam => seam.Members.Intersect(aggregate, StringComparer.Ordinal)
				.Select(member => $"{seam.Interface}.{member} is declared by the aggregate too — the port would be reachable through IPatchBridge"))
			.ToArray();

		Assert.Empty(reachable);
	}

	/// <summary>One name, one door: a member declared by two seams — or by a seam and the aggregate — would be reachable through either, which is how the wall grows back.</summary>
	[Fact]
	public void NoMemberName_IsSharedByTwoSeams()
	{
		var doors = Seams
			.SelectMany(seam => seam.Members.Select(member => (Seam: seam.Interface, Member: member)))
			.Concat(AggregateMembers.Select(member => (Seam: "IPatchBridge", Member: member)))
			.GroupBy(pair => pair.Member, StringComparer.Ordinal)
			.Where(group => group.Count() > 1)
			.Select(group => $"{group.Key}: {string.Join(" + ", group.Select(pair => pair.Seam))}")
			.ToArray();

		Assert.Empty(doors);
	}

	[Fact]
	public void NativeConsoleRouting_KeepsTheNativeSurfaceAndRecallPath()
	{
		var patch = RepositoryPaths.ReadText(AdapterDir + "Patches/NativeConsolePatches.cs");
		var bridge = RepositoryPaths.ReadText(PortsBridgeFile);
		var adapter = RepositoryPaths.ReadText(AdapterDir + "GameAdapter.cs");

		Assert.Contains("private static void Postfix(ConsoleScript __instance)", patch, StringComparison.Ordinal);
		Assert.DoesNotContain("OpenCommandConsole", patch, StringComparison.Ordinal);
		Assert.Contains("bool addToLog = true", patch, StringComparison.Ordinal);
		Assert.Contains("ConsoleScript.SearchExact(args[0]) is { } native", patch, StringComparison.Ordinal);
		Assert.Contains("!native.custom || IsConfiguredNativeAlias(__instance, native)", patch, StringComparison.Ordinal);
		Assert.Contains("instance.settings?.customCommands", patch, StringComparison.Ordinal);
		Assert.Contains("ShouldRunNativeLocalCommand(args[0], native.custom)", patch, StringComparison.Ordinal);
		Assert.Contains("RouteConsoleCommand(__instance, args, addToLog)", patch, StringComparison.Ordinal);
		Assert.Contains("if (addToLog)", bridge, StringComparison.Ordinal);
		Assert.Contains("AddCommandToLogAndClearInput", bridge, StringComparison.Ordinal);
		Assert.Contains("instance.logs = []", bridge, StringComparison.Ordinal);
		Assert.Contains("instance.logText.text = string.Empty", bridge, StringComparison.Ordinal);
		Assert.Contains("BindNativeOutput", adapter, StringComparison.Ordinal);
		Assert.Contains("LogToConsole", adapter, StringComparison.Ordinal);
	}

	/// <summary>
	/// The class serves the aggregate and nothing else: the port-shaped seams live in
	/// <see cref="PortsBridgeFile"/> since the watchlist split (2026-11-07), so a port
	/// member reappearing here would be a second door.
	/// </summary>
	[Fact]
	public void Bridge_ImplementsExactlyTheAggregate() =>
		Assert.Equal(Census(["IPatchBridge"]), Census(BaseList(BridgeFile)));

	/// <summary>
	/// The class serves the aggregate and its composed seams, nothing else: its public
	/// surface is exactly the aggregate's members plus the composed seams', so a new
	/// public member is a red whether it was declared on an interface or only on the
	/// class, and a member removed from an interface but left here is caught too (it
	/// would be an orphan surface no patch can reach by contract).
	/// </summary>
	[Fact]
	public void Bridge_PublicSurface_IsExactlyTheAggregateAndItsComposedSeams()
	{
		var expected = AggregateMembers
			.Concat(Seams.Where(seam => seam.Composed).SelectMany(seam => seam.Members));

		Assert.Equal(Census(expected), Census(PublicMembers(BridgeFile)));
	}

	/// <summary>The ports bridge serves exactly the port-shaped seams the aggregate does not carry — one implementation object, bound beside the aggregate.</summary>
	[Fact]
	public void PortsBridge_ImplementsExactlyThePortsTheAggregateDoesNotCarry() =>
		Assert.Equal(Census(BridgePorts), Census(BaseList(PortsBridgeFile)));

	/// <summary>The ports bridge's public surface is exactly the ports' members, and it declares no implementation members of its own: a new member is a new door and fails here.</summary>
	[Fact]
	public void PortsBridge_PublicSurface_IsExactlyThePortSeamsItServes()
	{
		var expected = Seams
			.Where(seam => BridgePorts.Contains(seam.Interface, StringComparer.Ordinal))
			.SelectMany(seam => seam.Members);

		Assert.Equal(Census(expected), Census(PublicMembers(PortsBridgeFile)));
		Assert.Empty(NonPublicMembers(PortsBridgeFile));
	}

	[Fact]
	public void Bridge_DeclaresExactlyThePinnedImplementationMembers()
	{
		// The floor moved from 5 to 4 with the compatibility sweep (2026-10-31): the class's only private helper, GetRemoteProxyItemId, was a fallback for a build
		// that never shipped and had no callers, so it went. A pin emptied alongside its class still fails here.
		Assert.True(
			BridgeImplementationMembers.Length >= 4,
			$"the pinned implementation census holds only {BridgeImplementationMembers.Length} name(s) — the pin was emptied, not the class");

		Assert.Equal(Census(BridgeImplementationMembers), Census(NonPublicMembers(BridgeFile)));
	}

	[Fact]
	public void Seam_DeclaresExactlyThePinnedMembers() =>
		Assert.Equal(Census(SeamMembers), Census(DeclaredMembers(SeamFile)));

	/// <summary>
	/// The census's own contract, on samples rather than on the tree: every member
	/// kind it reads is seen — a field per declarator, a property, an event, an
	/// indexer, an expression-bodied method — and a name that only APPEARS in a
	/// doc comment, a cref or a call is not a declaration.
	/// </summary>
	[Theory]
	[InlineData("internal interface ISample { void One(); bool Two { get; } }", "One,Two")]
	[InlineData("internal sealed class Sample { private int _a, _b; public void One() { } public bool Two => true; public event System.Action Changed; }", "Changed,One,Two,_a,_b")]
	[InlineData("internal sealed class Sample { public int this[int i] => i; public static void Three<T>(T value) { } }", "Three,this[]")]
	[InlineData("/// <summary>Calls <see cref=\"Missing\"/> and One().</summary>\ninternal interface ISample { void One(); } // Two()\n", "One")]
	[InlineData("internal sealed class Sample { public Sample(int x) { } ~Sample() { } public static Sample operator +(Sample a, Sample b) => a; private sealed class Nested { public void Hidden() { } } }", "")]
	public void TheCensus_ReadsDeclarationsAndIgnoresMentions(string source, string expected) =>
		Assert.Equal(expected, Census(DeclaredMembersOf(source)), StringComparer.Ordinal);

	/// <summary>The members the file's single top-level type declares.</summary>
	private static string[] DeclaredMembers(string relativePath) =>
		DeclaredMembersOf(RepositoryPaths.ReadText(relativePath));

	private static string[] DeclaredMembersOf(string source) =>
		[.. TypeOf(source).Members.SelectMany(Names)];

	/// <summary>The public half of the same census.</summary>
	private static string[] PublicMembers(string relativePath) =>
		[.. TypeOf(RepositoryPaths.ReadText(relativePath)).Members.Where(HasPublicModifier).SelectMany(Names)];

	/// <summary>The non-public half: the implementation detail the seam does not promise.</summary>
	private static string[] NonPublicMembers(string relativePath) =>
		[.. TypeOf(RepositoryPaths.ReadText(relativePath)).Members.Where(member => !HasPublicModifier(member)).SelectMany(Names)];

	/// <summary>The interfaces one file's type lists after its colon, by simple name.</summary>
	private static string[] BaseList(string relativePath)
	{
		var type = TypeOf(RepositoryPaths.ReadText(relativePath));
		return type.BaseList is null
			? []
			: [.. type.BaseList.Types.Select(baseType => SimpleName(baseType.Type))];
	}

	private static TypeDeclarationSyntax TypeOf(string source) =>
		CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview))
			.GetRoot()
			.DescendantNodes()
			.OfType<TypeDeclarationSyntax>()
			.FirstOrDefault()
		?? throw new InvalidOperationException("no type declaration in the scanned source — this rule would pass by checking nothing");

	private static bool HasPublicModifier(MemberDeclarationSyntax member) =>
		member.Modifiers.Any(SyntaxKind.PublicKeyword);

	/// <summary>
	/// A member's readable name. Constructors, destructors, operators and nested
	/// types contribute nothing: they are not part of what a patch may call
	/// through a seam.
	/// </summary>
	private static IEnumerable<string> Names(MemberDeclarationSyntax member) => member switch
	{
		FieldDeclarationSyntax field => field.Declaration.Variables.Select(variable => variable.Identifier.ValueText),
		EventFieldDeclarationSyntax eventField => eventField.Declaration.Variables.Select(variable => variable.Identifier.ValueText),
		PropertyDeclarationSyntax property => [property.Identifier.ValueText],
		EventDeclarationSyntax @event => [@event.Identifier.ValueText],
		IndexerDeclarationSyntax => ["this[]"],
		MethodDeclarationSyntax method => [method.Identifier.ValueText],
		_ => [],
	};

	private static string SimpleName(TypeSyntax type) => type switch
	{
		GenericNameSyntax generic => generic.Identifier.ValueText,
		QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
		_ => type.ToString(),
	};

	private static string Census(IEnumerable<string> members) =>
		string.Join(",", members.OrderBy(name => name, StringComparer.Ordinal));
}
