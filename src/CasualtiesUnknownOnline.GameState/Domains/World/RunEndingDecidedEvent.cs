namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>A new ending choice for the current layer. It leaves the generation baseline intact.</summary>
public sealed record RunEndingDecidedEvent(RunState Run) : RunEvent;
