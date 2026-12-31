namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal readonly record struct ProfileMetrics(long Time, double ProcessCpu, double MainCpu,
	long WorkingSet, long Private, long Managed, int Collections, double Gap, int Fps = -1, int TypicalFps = 0)
{
	// Keep resource history across focus, scene and cap changes. Rates only make
	// sense within the pacing context that produced them.
	internal ProfileMetrics ForContext(ProfileFrameRate? source, ProfileFrameRate? current) =>
		source == current ? this : this with { Fps = -1, TypicalFps = 0 };
}
