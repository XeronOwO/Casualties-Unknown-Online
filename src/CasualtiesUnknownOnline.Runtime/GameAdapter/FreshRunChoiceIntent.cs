namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Preserves a fresh-run character-choice requirement across refused and retried world invitations.</summary>
internal sealed class FreshRunChoiceIntent
{
	internal bool Pending { get; private set; }

	internal void Observe(bool freshRun) => Pending |= freshRun;
	internal void Started() => Pending = false;
	internal void Reset() => Pending = false;
}
