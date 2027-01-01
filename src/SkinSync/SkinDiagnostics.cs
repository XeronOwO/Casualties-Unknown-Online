using Microsoft.Extensions.Logging;

namespace SkinSyncMod;

internal static class SkinDiagnostics
{
	internal static ILogger? Log;
	internal static void Warn(string step) =>
		Log?.LogWarning("Skin Sync could not process {Step}. Keeping the original visual where needed.", step);
}
