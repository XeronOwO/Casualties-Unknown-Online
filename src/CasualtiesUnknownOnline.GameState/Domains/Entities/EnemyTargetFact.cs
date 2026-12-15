namespace CasualtiesUnknownOnline.GameState.Domains.Entities;

/// <summary>A player in the current world. The position stream can arrive before the render body.</summary>
public readonly record struct EnemyTargetFact(ulong PlayerId, (float X, float Y) Position, bool IsLocal, bool HasBody);
