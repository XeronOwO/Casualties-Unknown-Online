namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal sealed class ProfileSegment(string name, int request, int threshold)
{
	internal string Name { get; } = name;
	internal int Request { get; } = request;
	internal int Threshold { get; } = threshold;
	internal ProfileSlowdown? Slowdown { get; init; }
	internal volatile bool Stalled;
	internal double InitialGapMs;
	internal bool Manual => Request != 0;
	internal volatile bool StopRequested;
	internal volatile int Samples;
	internal double TotalCostMs;
	internal double PeakCostMs;
}
