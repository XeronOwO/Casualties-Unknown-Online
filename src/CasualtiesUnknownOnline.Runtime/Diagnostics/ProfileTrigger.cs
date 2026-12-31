namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal sealed class ProfileTrigger
{
	internal const bool EnabledByDefault = true;
	internal const int DefaultThresholdMs = 2000;
	private long _suppressed = -1;

	// Pipeline creation and world generation both do long stretches of synchronous work.
	// Keep the watchdog running so a permanently stuck load still leaves a profile.
	internal static int Threshold(bool enabled, int milliseconds, bool loading) =>
		!enabled ? 0 : loading ? 10000 : milliseconds;

	internal void Suppress(long heartbeat) => _suppressed = heartbeat;

	internal bool Automatic(long heartbeat, long now, long threshold) =>
		threshold > 0 && heartbeat != _suppressed && now - heartbeat >= threshold;
}
