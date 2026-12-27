namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal enum NativeStructurePlacementFailure
{
	None,
	UnknownStructure,
	WorldUnavailable,
	MissingNativeMap,
	UnsupportedTransform,
	EmptyStructure,
	OutsideLayer,
	UnsupportedTile,
	Occupied,
	StateCapacity,
	PlacementFailed,
	RollbackFailed,
}
