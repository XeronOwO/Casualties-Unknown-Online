namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal readonly record struct ProfileSlowdown(int Fps, int Typical, int Floor, int DropPercent)
{
	internal bool BelowFloor => Fps < Floor;
	internal string Description => BelowFloor
		? $"Slow updates at {Fps} FPS, below {Floor} FPS"
		: $"Slow updates at {Fps} FPS, typical {Typical} FPS, drop threshold {DropPercent}%";
}
