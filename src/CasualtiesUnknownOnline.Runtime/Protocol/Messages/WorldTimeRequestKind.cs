namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>Distinguishes player-controlled speed changes from native scripted resets.</summary>
public enum WorldTimeRequestKind
{
	// Keep Manual at zero so a missing wire field remains permission-gated.
	Manual,
	ScriptedReset,
}
