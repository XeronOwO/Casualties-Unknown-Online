using System;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>The local, non-persistent network profile used only by the acceptance fixture.</summary>
public readonly struct NetConditionsProfile(bool enabled, int latencyMs, int jitterMs, int lossPercent)
{
	public bool Enabled { get; } = enabled;
	public int LatencyMs { get; } = latencyMs;
	public int JitterMs { get; } = jitterMs;
	public int LossPercent { get; } = lossPercent;
	internal const int MaxLatencyMs = 5000;
	internal const int MaxJitterMs = 2000;

	internal static NetConditionsProfile Off => default;

	internal NetConditionsProfile Clamp() => new(Enabled,
		Math.Min(MaxLatencyMs, Math.Max(0, LatencyMs)),
		Math.Min(MaxJitterMs, Math.Max(0, JitterMs)),
		Math.Min(100, Math.Max(0, LossPercent)));

	internal bool Drops(bool reliable, double roll) => Enabled && !reliable && roll * 100.0 < LossPercent;

	internal int DelayMs(double roll) => Enabled && LatencyMs > 0
		? Math.Max(0, LatencyMs + (int)Math.Round((roll * 2.0 - 1.0) * JitterMs))
		: 0;
}
