namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Decides whether a known carrier state makes an active carry relation unsafe to keep.</summary>
internal static class CarriedBodyReleasePolicy
{
	/// <summary>Only the carrier's owner knows if native Ragdoll has run. A jump keeps standing true.</summary>
	internal static bool ShouldReleaseLocal(bool alive, bool conscious, bool standing)
	{
		return !standing || ShouldRelease(alive, conscious);
	}

	/// <summary>
	/// Unknown state is deliberately not a release signal. Once a state is known,
	/// either death or unconsciousness releases the relation; a live conscious
	/// carrier keeps it.
	/// </summary>
	internal static bool ShouldRelease(bool? alive, bool? conscious) =>
		alive.HasValue && conscious.HasValue && (!alive.Value || !conscious.Value);
}
