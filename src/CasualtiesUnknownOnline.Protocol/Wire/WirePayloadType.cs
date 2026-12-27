namespace CasualtiesUnknownOnline.Protocol.Wire;

/// <summary>
/// Numeric payload identity for the Phase C protocol. Critical kernel payloads
/// use low, stable IDs; non-critical presentation effects are reserved in the
/// upper range. Receivers reject unknown critical payloads and ignore unknown
/// non-critical effects.
/// </summary>
public enum WirePayloadType
{
	// Commands (critical)
	ItemSpawnCommand = 1,
	ItemPickupCommand = 2,
	ItemDropCommand = 3,
	ItemDestroyCommand = 4,
	ItemUpdateStateCommand = 5,
	ItemTransferCommand = 6,
	ItemContainerSyncCommand = 7,
	RunStartCommand = 8,
	AdvanceLayerCommand = 9,
	RecordTrapConsumedCommand = 10,
	RecordBuildingEntityHealthCommand = 11,
	RecordOpenedEntityCommand = 12,
	UpdatePlayerStatusCommand = 14,
	UpsertEnemyCommand = 16,
	RemoveEnemyCommand = 17,
	UpdateFluidRegionCommand = 19,
	SetPlayerCarryCommand = 21,
	ClearPlayerCarryCommand = 22,
	RecordEnemyBiteCommand = 23,
	RecordEnemyLungeCommand = 24,
	RecordEnemyEffectCommand = 25,
	RecordTrapStateCommand = 26,
	ItemApplyLimbCommand = 27,
	ItemRemoveLimbCommand = 28,
	ItemDataWriteCommand = 29,
	ItemUseCommand = 30,
	ItemContainerTakeOutCommand = 31,
	ActivateMercenaryRunCommand = 32,

	// Kernel events (critical)
	ItemSpawnedEvent = 101,
	ItemRelocatedEvent = 102,
	ItemDestroyedEvent = 103,
	ItemDataUpdatedEvent = 104,
	RunStartedEvent = 105,
	RunAdvancedEvent = 106,
	TrapConsumedEvent = 107,
	BuildingEntityHealthUpdatedEvent = 108,
	OpenedEntityEvent = 109,
	WorldEntitiesResetEvent = 110,
	PlayerStatusUpdatedEvent = 111,
	EnemyUpsertedEvent = 113,
	EnemyRemovedEvent = 114,
	FluidRegionUpdatedEvent = 116,
	PlayerCarrySetEvent = 118,
	PlayerCarryClearedEvent = 119,
	PlayerInventoryTransferEvent = 120,
	PlayerHealResultEvent = 121,
	PlayerItemUseResultEvent = 122,
	EnemyBiteResultEvent = 123,
	EnemyLungeResultEvent = 124,
	EnemyEffectResultEvent = 125,
	TrapStateChangedEvent = 126,
	WorldItemsResetEvent = 127,
	PlacedNativeStructureEvent = 128,

	// Envelope families
	CommittedBatch = 100,

	// Checkpoint / streams
	CheckpointChunk = 201,
	RangeRequestCommand = 202,
	CommandRejected = 203,
	StateStream = 301,
	ItemSnapshotStream = 302,
	WorldItemsSnapshotStream = 303,
	PlayerStateStream = 304,
	EnemyStateStream = 305,

	// Direct medical operation update traffic classification (not a ProtocolFrame
	// envelope type; these values only group adaptive traffic observations).
	MedicalInjectionUpdate = 306,
	MedicalShrapnelPositionUpdate = 307,
	MedicalOperationOtherUpdate = 308,

	// Direct fluid-region traffic classification (not a ProtocolFrame envelope
	// type; these values only group adaptive traffic observations so the diff
	// and full-viewport cadences do not cross-pollute each other's estimates).
	FluidRegionDiff = 309,
	FluidRegionFull = 310,

	// Non-critical presentation effects (reserved)
	PresentationEffect = 1001,
}
