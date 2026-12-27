namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>A reusable native structure placement and the creator identity used by its restored children.</summary>
public sealed record PlacedNativeStructureFact(string StructureId, int OriginX, int OriginY, ulong CreatorSteamId);
