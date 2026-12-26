using CasualtiesUnknownOnline.Runtime.Session.HostRules;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Read host visibility limits again on every action and while a camera remains attached.</summary>
internal readonly record struct SpectatorAccess(bool CanWatch, bool CanFreeFly, bool MirrorEffects)
{
	internal static SpectatorAccess Resolve(HostRuleSet? rules, bool command, bool alive, bool conscious,
		bool sleeping, bool ending, bool freeFly)
	{
		var watch = command || (rules?.AllowSpectating == true && (!alive || !conscious || sleeping || ending));
		var roam = watch && (command || rules?.AllowSpectatorFreeCamera == true);
		return new(watch, roam, watch && !freeFly && rules?.SpectatorMirrorEffects == true);
	}
}
