namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>A compound key, its value shape and an optional catalogue key for a field-specific hint.</summary>
public sealed record ItemStateKeyShape(string Name, ItemStateShape Shape, string? HintKey = null);
