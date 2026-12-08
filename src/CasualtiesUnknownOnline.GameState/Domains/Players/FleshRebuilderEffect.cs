namespace CasualtiesUnknownOnline.GameState.Domains.Players;

/// <summary>The single field group changed by a stock head treatment. The patient selects it;
/// the host can project only that branch, not import a body snapshot. Values ride the committed result.</summary>
public enum FleshRebuilderEffect
{
	None = 0,
	RestoreFirstEye = 1,
	RestoreFace = 2,
	RestoreSecondEye = 3,
	RestoreTissue = 4,
}
