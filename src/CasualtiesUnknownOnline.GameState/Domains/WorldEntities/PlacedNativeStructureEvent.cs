namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>A reusable native structure was placed in the current layer.</summary>
public sealed record PlacedNativeStructureEvent(PlacedNativeStructureFact Structure) : WorldEntityEvent;
