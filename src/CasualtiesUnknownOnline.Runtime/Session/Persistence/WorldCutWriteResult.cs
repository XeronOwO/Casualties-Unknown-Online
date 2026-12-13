using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Persistence;

/// <summary>
/// What one cut write resolved to. A refusal carries the reason the trigger's
/// caller reports (the console line and the log both show it); a success
/// carries the numbers the report names, so nothing has to re-read the archive
/// to say what was stored.
/// </summary>
/// <param name="Success">True = a snapshot was committed.</param>
/// <param name="Detail">The refusal reason ("" on success).</param>
/// <param name="Revision">The kernel revision the cut froze.</param>
/// <param name="Layer">The run's layer index at the cut instant (-1 when unknown).</param>
/// <param name="Files">Payload files written.</param>
/// <param name="BlockRows">World-block rows (the block diff plus the game's own damage rows).</param>
/// <param name="TransientRows">World-transient rows.</param>
/// <param name="PlacementCorrections">Member-item placements the cut reconciled between the kernel and the character file (one per id added or removed) — named in the report because it means a cut landed inside a report window.</param>
/// <param name="BackupPath">The backup archive the transaction produced.</param>
internal sealed record WorldCutWriteResult(
	bool Success,
	string Detail,
	ulong Revision,
	int Layer,
	int Files,
	int BlockRows,
	int TransientRows,
	int PlacementCorrections,
	string BackupPath)
{
	internal ConsoleAnswerPart? Refusal { get; init; }

	internal static WorldCutWriteResult Refused(string detail, ConsoleAnswerPart refusal) =>
		new(false, detail, 0, -1, 0, 0, 0, 0, string.Empty) { Refusal = refusal };

	internal static WorldCutWriteResult Captured(
		ulong revision, int layer, int files, int blockRows, int transientRows, int placementCorrections, string backupPath) =>
		new(true, string.Empty, revision, layer, files, blockRows, transientRows, placementCorrections, backupPath);
}
