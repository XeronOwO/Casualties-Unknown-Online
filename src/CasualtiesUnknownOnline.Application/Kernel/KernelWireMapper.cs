using System;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>
/// Maps between the deterministic kernel model and the Phase C wire DTOs. The
/// kernel &lt;-&gt; wire vocabulary is pure, so it lives with the layer that owns
/// the replication surface; the legacy protobuf messages a version adapter and
/// the Game Adapter still speak stay on the Runtime side of the boundary. The
/// mapper is pure and has no network/session state.
/// </summary>
public static class KernelWireMapper
{
	// ===== Kernel -> Wire =====

	public static WireRandomStream ToWireRandomStream(RandomStreamState state) =>
		new()
		{
			Name = state.Name,
			State = state.State,
			DecidedValues = [.. state.DecidedValues],
		};

	public static RandomStreamState FromWireRandomStream(WireRandomStream stream) =>
		new(stream.Name, stream.State, [.. stream.DecidedValues]);

	public static WireItem ToWireItem(ItemState state) =>
		new()
		{
			Identity = ToWireIdentity(state.Identity),
			Revision = state.Revision,
			Location = ToWireLocation(state.Location),
			Data = ToWireData(state.Data),
		};

	public static WireItemIdentity ToWireIdentity(ItemIdentity identity) =>
		new()
		{
			InstanceId = identity.InstanceId,
			DefinitionId = identity.DefinitionId,
		};

	public static WireItemLocation ToWireLocation(ItemLocation location) =>
		new()
		{
			Kind = location.Kind switch
			{
				ItemLocationKind.World => WireItemLocationKind.World,
				ItemLocationKind.Carried => WireItemLocationKind.Carried,
				ItemLocationKind.Contained => WireItemLocationKind.Contained,
				ItemLocationKind.Applied => WireItemLocationKind.Applied,
				ItemLocationKind.Terminal => WireItemLocationKind.Terminal,
				_ => throw new ArgumentOutOfRangeException(nameof(location), location.Kind, "unknown item location kind"),
			},
			Owner = location.Owner.Value,
			ParentItemId = location.ParentItemId,
			LimbIndex = location.Kind == ItemLocationKind.Applied ? location.LimbIndex : null,
			Charger = location.Socket is { } socket ? new WireVector2 { X = socket.X, Y = socket.Y } : null,
			ChargerSlot = location.Socket?.Slot,
			X = location.X,
			Y = location.Y,
		};

	public static WireItemData ToWireData(ItemData data) =>
		new()
		{
			Condition = data.Condition,
			Favourited = data.Favourited,
			SlotIndex = data.SlotIndex,
			Label = string.IsNullOrEmpty(data.Label) ? null : data.Label,
			ColorSwatch = data.ColorSwatch,
			Liquids = [.. data.Liquids.Select(l => new WireLiquidStack { LiquidId = l.LiquidId, Amount = l.Amount })],
			Components = [.. data.Components.Select(KernelComponentWireMapper.ToWire)],
		};

	public static WireCommittedBatch ToWireBatch(CommittedBatch batch) =>
		new()
		{
			OperationId = batch.OperationId.Value,
			GlobalRevision = batch.GlobalRevision,
			Actor = batch.Actor.Value,
			Authority = (int)batch.Authority,
			RunEpoch = batch.RunEpoch.Value,
			Preconditions = [.. batch.Preconditions.Select(p => new WireExpectedRevision
			{
				AggregateId = p.AggregateId,
				Revision = p.Revision,
			})],
			Events = [.. batch.Events.Select(ToWireEvent)],
		};

	public static WireEvent ToWireEvent(GameEvent @event) =>
		@event switch
		{
			ItemSpawnedEvent spawned => ItemSpawnWireMapper.ToWireEvent(spawned),
			ItemRelocatedEvent relocated => new WireEvent
			{
				Kind = WireEventKind.ItemRelocated,
				Identity = ToWireIdentity(relocated.Identity),
				OldRevision = relocated.OldRevision,
				NewRevision = relocated.NewRevision,
				OldLocation = ToWireLocation(relocated.OldLocation),
				NewLocation = ToWireLocation(relocated.NewLocation),
				NewData = relocated.NewData is null ? null : ToWireData(relocated.NewData.Value),
			},
			ItemDestroyedEvent destroyed => new WireEvent
			{
				Kind = WireEventKind.ItemDestroyed,
				Identity = ToWireIdentity(destroyed.Identity),
				NewRevision = destroyed.Revision,
				NewLocation = ToWireLocation(destroyed.TerminalLocation),
				TerminalKind = destroyed.Kind switch
				{
					TerminalKind.Consumed => WireTerminalKind.Consumed,
					TerminalKind.Destroyed => WireTerminalKind.Destroyed,
					TerminalKind.ReplacedBy => WireTerminalKind.ReplacedBy,
					_ => throw new ArgumentOutOfRangeException(nameof(destroyed.Kind), destroyed.Kind, "unknown terminal kind"),
				},
			},
			ItemDataUpdatedEvent updated => new WireEvent
			{
				Kind = WireEventKind.ItemDataUpdated,
				Identity = ToWireIdentity(updated.Identity),
				OldRevision = updated.OldRevision,
				NewRevision = updated.NewRevision,
				OldData = ToWireData(updated.OldData),
				NewData = ToWireData(updated.NewData),
			},
			WorldItemsResetEvent => new WireEvent
			{
				Kind = WireEventKind.WorldItemsReset,
			},
			RunStartedEvent started => RunEventWire(WireEventKind.RunStarted, started.Run),
			RunAdvancedEvent advanced => RunEventWire(WireEventKind.RunAdvanced, advanced.Run),
			RunEndingDecidedEvent ending => RunEventWire(WireEventKind.RunEndingDecided, ending.Run),
			LayerModifierDecidedEvent modifier => RunEventWire(WireEventKind.LayerModifierDecided, modifier.Run),
			MercenaryRunActivatedEvent merc => RunEventWire(WireEventKind.MercenaryRunActivated, merc.Run),
			TrapConsumedEvent trap => new WireEvent
			{
				Kind = WireEventKind.TrapConsumed,
				EntityPosition = KernelDomainWireMapper.ToWireEntityPosition(trap.Position),
				EntityKind = trap.Kind,
				Extra = trap.Extra,
				TriggeredAtMs = trap.TriggeredAtMs,
				Exchange = KernelDomainWireMapper.ToWireExchange(trap.Exchange),
			},
			BuildingEntityHealthUpdatedEvent health => new WireEvent
			{
				Kind = WireEventKind.BuildingEntityHealthUpdated,
				EntityPosition = KernelDomainWireMapper.ToWireEntityPosition(health.Position),
				Health = health.Health,
			},
			OpenedEntityEvent opened => new WireEvent
			{
				Kind = WireEventKind.OpenedEntity,
				EntityPosition = KernelDomainWireMapper.ToWireEntityPosition(opened.Position),
			},
			WorldEntitiesResetEvent => new WireEvent
			{
				Kind = WireEventKind.WorldEntitiesReset,
			},
			PlacedNativeStructureEvent structure => KernelDomainWireMapper.ToWirePlacedNativeStructureEvent(structure),
			TrapStateChangedEvent trapState => KernelDomainWireMapper.ToWireTrapStateEvent(trapState),
			PlayerStatusUpdatedEvent updated => new WireEvent
			{
				Kind = WireEventKind.PlayerStatusUpdated,
				PlayerState = KernelDomainWireMapper.ToWirePlayerState(updated.State),
				PreviousPlayerSteamId = updated.PreviousSteamId,
			},
			PlayerCarrySetEvent carrySet => new WireEvent
			{
				Kind = WireEventKind.PlayerCarrySet,
				CarrierSteamId = carrySet.CarrierSteamId,
				CarriedSteamId = carrySet.CarriedSteamId,
			},
			PlayerCarryClearedEvent carryClear => new WireEvent
			{
				Kind = WireEventKind.PlayerCarryCleared,
				CarrierSteamId = carryClear.CarrierSteamId,
				CarriedSteamId = carryClear.CarriedSteamId,
			},
			PlayerInventoryTransferEvent transfer => new WireEvent
			{
				Kind = WireEventKind.PlayerInventoryTransfer,
				PlayerInteraction = KernelPlayerInteractionWireMapper.ToWire(transfer),
			},
			PlayerHealResultEvent heal => new WireEvent
			{
				Kind = WireEventKind.PlayerHealResult,
				PlayerInteraction = KernelPlayerInteractionWireMapper.ToWire(heal),
			},
			PlayerItemUseResultEvent use => new WireEvent
			{
				Kind = WireEventKind.PlayerItemUseResult,
				PlayerInteraction = KernelPlayerInteractionWireMapper.ToWire(use),
			},
			EnemyBiteResultEvent bite => new WireEvent
			{
				Kind = WireEventKind.EnemyBiteResult,
				EnemyCombat = KernelEnemyCombatWireMapper.ToWire(bite),
			},
			EnemyLungeResultEvent lunge => new WireEvent
			{
				Kind = WireEventKind.EnemyLungeResult,
				EnemyCombat = KernelEnemyCombatWireMapper.ToWire(lunge),
			},
			EnemyEffectResultEvent effect => new WireEvent
			{
				Kind = WireEventKind.EnemyEffectResult,
				EnemyCombat = KernelEnemyCombatWireMapper.ToWire(effect),
			},
			EnemyUpsertedEvent upserted => new WireEvent
			{
				Kind = WireEventKind.EnemyUpserted,
				EnemyState = KernelDomainWireMapper.ToWireEnemyState(upserted.State),
			},
			EnemyRemovedEvent removed => new WireEvent
			{
				Kind = WireEventKind.EnemyRemoved,
				EntityId = KernelDomainWireMapper.ToWireEntityId(removed.EntityId),
			},
			EnemiesResetEvent => new WireEvent
			{
				Kind = WireEventKind.EnemiesReset,
			},
			FluidRegionUpdatedEvent fluid => new WireEvent
			{
				Kind = WireEventKind.FluidRegionUpdated,
				FluidState = KernelDomainWireMapper.ToWireFluidRegionState(fluid.State),
			},
			FluidsResetEvent => new WireEvent
			{
				Kind = WireEventKind.FluidsReset,
			},
			_ => throw new ArgumentOutOfRangeException(nameof(@event), @event.GetType().Name, "no wire mapping for kernel event"),
		};

	// ===== Wire -> Kernel =====

	public static ItemState FromWireItem(WireItem item) =>
		new(
			FromWireIdentity(item.Identity),
			item.Revision,
			FromWireLocation(item.Location))
		{
			Data = FromWireData(item.Data),
		};

	public static ItemIdentity FromWireIdentity(WireItemIdentity identity) =>
		new(identity.InstanceId, identity.DefinitionId);

	internal static bool ClaimsBatterySocket(WireItemLocation? location) =>
		location is { Charger: not null } or { ChargerSlot: not null };

	public static ItemLocation FromWireLocation(WireItemLocation location)
	{
		if (ClaimsBatterySocket(location))
		{
			if (location.Kind != WireItemLocationKind.World || location.ParentItemId != 0
				|| !float.IsFinite(location.X) || !float.IsFinite(location.Y)
				|| location.Charger is not { } charger || location.ChargerSlot is not { } slot
				|| !new BatterySocket(charger.X, charger.Y, slot).Valid)
			{
				throw new InvalidOperationException("Invalid world battery binding.");
			}

			return ItemLocation.World(location.X, location.Y) with { Socket = new BatterySocket(charger.X, charger.Y, slot) };
		}

		return location.Kind switch
		{
			WireItemLocationKind.World => ItemLocation.World(location.X, location.Y, location.ParentItemId),
			WireItemLocationKind.Carried => ItemLocation.Carried(new ActorId(location.Owner)),
			WireItemLocationKind.Contained => ItemLocation.Contained(new ActorId(location.Owner), location.ParentItemId),
			WireItemLocationKind.Applied => ItemLocation.Applied(new ActorId(location.Owner), RequireLimbIndex(location)),
			WireItemLocationKind.Terminal => ItemLocation.Terminal(),
			_ => throw new ArgumentOutOfRangeException(nameof(location), location.Kind, "unknown wire item location kind"),
		};
	}

	/// <summary>
	/// An applied location states WHICH limb, and the wire cannot default it: limb
	/// 0 is the head, so an absent limb read as 0 would silently place the item on
	/// a limb the sender never named. A row that omits it is refused here, which
	/// the archive's per-entry salvage turns into a NAMED skip of that one row
	/// instead of an item that appears on the wrong limb.
	/// </summary>
	private static int RequireLimbIndex(WireItemLocation location) =>
		location.LimbIndex
		?? throw new ArgumentOutOfRangeException(nameof(location), "an applied item location must name the limb the item is installed on");

	public static ItemData FromWireData(WireItemData data) =>
		new(
			data.Condition,
			data.Favourited,
			data.SlotIndex,
			[.. data.Liquids.Select(l => new ItemLiquidStack(l.LiquidId, l.Amount))],
			[.. data.Components.Select(KernelComponentWireMapper.FromWire)],
			data.Label ?? "",
			data.ColorSwatch);

	public static CommittedBatch FromWireBatch(WireCommittedBatch batch, RunEpoch fallbackEpoch) =>
		new(
			new OperationId(batch.OperationId),
			batch.GlobalRevision,
			new ActorId(batch.Actor),
			(AuthorityKind)batch.Authority,
			batch.RunEpoch == 0 ? fallbackEpoch : new RunEpoch(batch.RunEpoch),
			[.. batch.Preconditions.Select(p => new ExpectedRevision(p.AggregateId, p.Revision))],
			[.. batch.Events.Select(FromWireEvent)]);

	public static GameEvent FromWireEvent(WireEvent @event) =>
		@event.Kind switch
		{
			WireEventKind.ItemSpawned => ItemSpawnWireMapper.FromWireEvent(@event),
			WireEventKind.ItemRelocated => new ItemRelocatedEvent(
				FromWireIdentity(@event.Identity),
				@event.OldRevision,
				@event.NewRevision,
				FromWireLocation(@event.OldLocation ?? new WireItemLocation { Kind = WireItemLocationKind.Terminal }),
				FromWireLocation(@event.NewLocation ?? new WireItemLocation { Kind = WireItemLocationKind.Terminal }),
				@event.NewData is null ? null : FromWireData(@event.NewData)),
			WireEventKind.ItemDestroyed => new ItemDestroyedEvent(
				FromWireIdentity(@event.Identity),
				@event.NewRevision,
				FromWireLocation(@event.NewLocation ?? new WireItemLocation { Kind = WireItemLocationKind.Terminal }),
				@event.TerminalKind switch
				{
					WireTerminalKind.Consumed => TerminalKind.Consumed,
					WireTerminalKind.Destroyed => TerminalKind.Destroyed,
					WireTerminalKind.ReplacedBy => TerminalKind.ReplacedBy,
					_ => TerminalKind.Destroyed,
				}),
			WireEventKind.ItemDataUpdated => new ItemDataUpdatedEvent(
				FromWireIdentity(@event.Identity),
				@event.OldRevision,
				@event.NewRevision,
				@event.OldData is null ? ItemData.Empty : FromWireData(@event.OldData),
				@event.NewData is null ? ItemData.Empty : FromWireData(@event.NewData)),
			WireEventKind.WorldItemsReset => new WorldItemsResetEvent(),
			WireEventKind.RunStarted => new RunStartedEvent(
				KernelDomainWireMapper.FromWireRun(@event.RunState ?? throw new InvalidOperationException("RunStarted event lacks run state"))),
			WireEventKind.RunAdvanced => new RunAdvancedEvent(
				KernelDomainWireMapper.FromWireRun(@event.RunState ?? throw new InvalidOperationException("RunAdvanced event lacks run state"))),
			WireEventKind.RunEndingDecided => new RunEndingDecidedEvent(
				KernelDomainWireMapper.FromWireRun(@event.RunState ?? throw new InvalidOperationException("RunEndingDecided event lacks run state"))),
			WireEventKind.LayerModifierDecided => new LayerModifierDecidedEvent(
				KernelDomainWireMapper.FromWireRun(@event.RunState ?? throw new InvalidOperationException("LayerModifierDecided event lacks run state"))),
			WireEventKind.MercenaryRunActivated => new MercenaryRunActivatedEvent(
				KernelDomainWireMapper.FromWireRun(@event.RunState ?? throw new InvalidOperationException("MercenaryRunActivated event lacks run state"))),
			WireEventKind.TrapConsumed => new TrapConsumedEvent(
				KernelDomainWireMapper.FromWireEntityPosition(@event.EntityPosition ?? throw new InvalidOperationException("TrapConsumed event lacks position")),
				@event.EntityKind,
				@event.Extra,
				@event.TriggeredAtMs)
			{ Exchange = KernelDomainWireMapper.FromWireExchange(@event.Exchange) },
			WireEventKind.BuildingEntityHealthUpdated => new BuildingEntityHealthUpdatedEvent(
				KernelDomainWireMapper.FromWireEntityPosition(@event.EntityPosition ?? throw new InvalidOperationException("BuildingEntityHealthUpdated event lacks position")),
				@event.Health),
			WireEventKind.OpenedEntity => new OpenedEntityEvent(
				KernelDomainWireMapper.FromWireEntityPosition(@event.EntityPosition ?? throw new InvalidOperationException("OpenedEntity event lacks position"))),
			WireEventKind.WorldEntitiesReset => new WorldEntitiesResetEvent(),
			WireEventKind.PlacedNativeStructure => KernelDomainWireMapper.FromWirePlacedNativeStructureEvent(@event),
			WireEventKind.TrapStateChanged => KernelDomainWireMapper.FromWireTrapStateEvent(@event),
			WireEventKind.PlayerStatusUpdated => new PlayerStatusUpdatedEvent(
				KernelDomainWireMapper.FromWirePlayerState(@event.PlayerState ?? throw new InvalidOperationException("PlayerStatusUpdated event lacks player state")),
				@event.PreviousPlayerSteamId),
			WireEventKind.PlayerCarrySet => new PlayerCarrySetEvent(
				@event.CarrierSteamId,
				@event.CarriedSteamId),
			WireEventKind.PlayerCarryCleared => new PlayerCarryClearedEvent(
				@event.CarrierSteamId,
				@event.CarriedSteamId),
			WireEventKind.PlayerInventoryTransfer => KernelPlayerInteractionWireMapper.FromWireInventoryTransfer(
				@event.PlayerInteraction ?? throw new InvalidOperationException("PlayerInventoryTransfer event lacks interaction payload")),
			WireEventKind.PlayerHealResult => KernelPlayerInteractionWireMapper.FromWireHealResult(
				@event.PlayerInteraction ?? throw new InvalidOperationException("PlayerHealResult event lacks interaction payload")),
			WireEventKind.PlayerItemUseResult => KernelPlayerInteractionWireMapper.FromWireItemUseResult(
				@event.PlayerInteraction ?? throw new InvalidOperationException("PlayerItemUseResult event lacks interaction payload")),
			WireEventKind.EnemyBiteResult => KernelEnemyCombatWireMapper.FromWireBiteResult(
				@event.EnemyCombat ?? throw new InvalidOperationException("EnemyBiteResult event lacks enemy combat payload")),
			WireEventKind.EnemyLungeResult => KernelEnemyCombatWireMapper.FromWireLungeResult(
				@event.EnemyCombat ?? throw new InvalidOperationException("EnemyLungeResult event lacks enemy combat payload")),
			WireEventKind.EnemyEffectResult => KernelEnemyCombatWireMapper.FromWireEffectResult(
				@event.EnemyCombat ?? throw new InvalidOperationException("EnemyEffectResult event lacks enemy combat payload")),
			WireEventKind.EnemyUpserted => new EnemyUpsertedEvent(
				KernelDomainWireMapper.FromWireEnemyState(@event.EnemyState ?? throw new InvalidOperationException("EnemyUpserted event lacks enemy state"))),
			WireEventKind.EnemyRemoved => new EnemyRemovedEvent(
				KernelDomainWireMapper.FromWireEntityId(@event.EntityId ?? throw new InvalidOperationException("EnemyRemoved event lacks entity id"))),
			WireEventKind.EnemiesReset => new EnemiesResetEvent(),
			WireEventKind.FluidRegionUpdated => new FluidRegionUpdatedEvent(
				KernelDomainWireMapper.FromWireFluidRegionState(@event.FluidState ?? throw new InvalidOperationException("FluidRegionUpdated event lacks fluid state"))),
			WireEventKind.FluidsReset => new FluidsResetEvent(),
			_ => throw new ArgumentOutOfRangeException(nameof(@event.Kind), @event.Kind, "unknown wire event kind"),
		};

	public static GameCommand FromWireCommand(WireCommand command, EnvelopeHeader header)
	{
		if (ClaimsBatterySocket(command.Location))
		{
			throw new InvalidOperationException("A client command cannot assign a charger slot.");
		}

		var operation = new OperationId(header.OperationId);
		var actor = new ActorId(header.SenderId);
		var epoch = new RunEpoch(header.RunEpoch);
		var authority = WireCommandAuthorityPolicy.Declared(command.Kind);
		var identity = FromWireIdentity(command.Identity);

		return command.Kind switch
		{
			WireCommandKind.ItemSpawn => ItemSpawnWireMapper.FromWireCommand(command, operation, actor, epoch, authority, identity),
			WireCommandKind.ActivateMercenaryRun => new ActivateMercenaryRunCommand(
				operation, actor, epoch, authority, command.LayerIndex, identity.InstanceId),
			// The container take-out is the SAME kernel relocation a pickup is — the item's
			// place becomes the sender's carried inventory — and it maps to the same command
			// for the same reason the use, the console write and the plain state report do:
			// one fact, one command; the WIRE kind is what makes the two claims distinguishable
			// to the host that judges them and to the sender that settles a refusal.
			WireCommandKind.ItemPickup or WireCommandKind.ItemContainerTakeOut => new PickUpItemCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				new ActorId(command.NewOwner),
				command.ExpectedRevision)
			{ LandingSlot = command.Data?.SlotIndex },
			WireCommandKind.ItemDrop => new DropItemCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				FromWireLocation(command.Location ?? throw new InvalidOperationException("drop command lacks location")),
				command.ExpectedRevision,
				command.Data is null ? null : FromWireData(command.Data)),
			WireCommandKind.ItemDestroy => new DestroyItemCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				command.TerminalKind switch
				{
					WireTerminalKind.Consumed => TerminalKind.Consumed,
					WireTerminalKind.Destroyed => TerminalKind.Destroyed,
					WireTerminalKind.ReplacedBy => TerminalKind.ReplacedBy,
					_ => TerminalKind.Destroyed,
				},
				command.ExpectedRevision),
			WireCommandKind.ItemApplyLimb => KernelLimbItemWireMapper.FromWireApplyLimbCommand(command, operation, actor, epoch, authority, identity.InstanceId),
			WireCommandKind.ItemRemoveLimb => KernelLimbItemWireMapper.FromWireRemoveLimbCommand(command, operation, actor, epoch, authority, identity.InstanceId),
			// A NATIVE USE and a console write are the SAME kernel fact as a state
			// update of the item — the row they write is the row the game would have
			// written — so all three map to the same command. What differs is the
			// CLAIM: the use kind is judged by the item's own data at the admission
			// seam (KernelCommandGateway), the console kind by the host's rule for the
			// verb, and the plain state report by neither.
			WireCommandKind.ItemUse => new UpdateItemStateCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				command.Data is null ? ItemData.Empty : FromWireData(command.Data),
				command.ExpectedRevision),
			WireCommandKind.ItemUpdateState => new UpdateItemStateCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				command.Data is null ? ItemData.Empty : FromWireData(command.Data),
				command.ExpectedRevision),
			// A console write is the SAME kernel fact as a native use of the item —
			// the row it writes is the row the game would have written — so it maps
			// to the same command. What differs is who may author it: the host's own
			// rule for the verb, judged by the admission seam on the wire kind
			// (KernelCommandGateway), before any of this reaches the domain.
			WireCommandKind.ItemDataWrite => new UpdateItemStateCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				command.Data is null ? ItemData.Empty : FromWireData(command.Data),
				command.ExpectedRevision),
			WireCommandKind.ItemTransfer => new TransferItemCommand(
				operation,
				actor,
				epoch,
				authority,
				identity.InstanceId,
				new ActorId(command.NewOwner),
				command.Data is null ? null : FromWireData(command.Data),
				command.ExpectedRevision),
			WireCommandKind.ItemContainerSync => new SyncContainerItemsCommand(
				operation,
				actor,
				epoch,
				authority,
				identity,
				command.Data is null ? ItemData.Empty : FromWireData(command.Data),
				[.. command.ContainerChildren.Select(c => new ContainerChildFact(
					c.Identity.InstanceId,
					c.Identity.DefinitionId,
					c.ParentItemId,
					FromWireData(c.Data)))]),
			WireCommandKind.RunStart => new StartRunCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireRun(command.RunState ?? throw new InvalidOperationException("RunStart command lacks run state"))),
			WireCommandKind.AdvanceLayer => new AdvanceLayerCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireRun(command.RunState ?? throw new InvalidOperationException("AdvanceLayer command lacks run state"))),
			WireCommandKind.RecordTrapConsumed => new RecordTrapConsumedCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireEntityPosition(command.EntityPosition ?? throw new InvalidOperationException("RecordTrapConsumed command lacks position")),
				command.EntityKind,
				command.Extra,
				command.TriggeredAtMs),
			WireCommandKind.RecordBuildingEntityHealth => new RecordBuildingEntityHealthCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireEntityPosition(command.EntityPosition ?? throw new InvalidOperationException("RecordBuildingEntityHealth command lacks position")),
				command.Health),
			WireCommandKind.RecordOpenedEntity => new RecordOpenedEntityCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireEntityPosition(command.EntityPosition ?? throw new InvalidOperationException("RecordOpenedEntity command lacks position"))),
			WireCommandKind.RecordTrapState => KernelDomainWireMapper.FromWireRecordTrapStateCommand(command, operation, actor, epoch, authority),
			WireCommandKind.UpdatePlayerStatus => new UpdatePlayerStatusCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWirePlayerState(command.PlayerState ?? throw new InvalidOperationException("UpdatePlayerStatus command lacks player state"))),
			WireCommandKind.SetPlayerCarry => new SetPlayerCarryCommand(
				operation,
				actor,
				epoch,
				authority,
				command.CarrierSteamId,
				command.CarriedSteamId),
			WireCommandKind.ClearPlayerCarry => new ClearPlayerCarryCommand(
				operation,
				actor,
				epoch,
				authority,
				command.CarrierSteamId,
				command.CarriedSteamId),
			WireCommandKind.RecordEnemyBite or WireCommandKind.RecordEnemyLunge or WireCommandKind.RecordEnemyEffect =>
				KernelEnemyCombatWireMapper.FromWireCommand(command, operation, actor, epoch, authority),
			WireCommandKind.UpsertEnemy => new UpsertEnemyCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireEnemyState(command.EnemyState ?? throw new InvalidOperationException("UpsertEnemy command lacks enemy state"))),
			WireCommandKind.RemoveEnemy => new RemoveEnemyCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireEntityId(command.EntityId ?? throw new InvalidOperationException("RemoveEnemy command lacks entity id"))),
			WireCommandKind.UpdateFluidRegion => new UpdateFluidRegionCommand(
				operation,
				actor,
				epoch,
				authority,
				KernelDomainWireMapper.FromWireFluidRegionState(command.FluidState ?? throw new InvalidOperationException("UpdateFluidRegion command lacks fluid state"))),
			_ => throw new ArgumentOutOfRangeException(nameof(command.Kind), command.Kind, "unknown wire command kind"),
		};
	}

	private static WireEvent RunEventWire(WireEventKind kind, RunState run) =>
		new() { Kind = kind, RunState = KernelDomainWireMapper.ToWireRun(run) };
}
