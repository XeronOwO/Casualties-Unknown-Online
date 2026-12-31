using System;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>A snapshot of the conditions that affect the player's normal Update rate.</summary>
internal readonly record struct ProfileFrameContext(bool Focused, bool Loading, bool InWorld, int VSync, int TargetFps)
{
	internal bool Eligible => Focused && !Loading;
	internal int Cap => VSync == 0 ? Math.Max(0, TargetFps) : 0;

	internal ProfileFrameRate? Monitor(int minimum, int dropPercent) =>
		Eligible ? new ProfileFrameRate(minimum, dropPercent, Cap) : null;
}
