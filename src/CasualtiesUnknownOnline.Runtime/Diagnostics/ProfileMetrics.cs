namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

internal readonly record struct ProfileMetrics(long Time, double ProcessCpu, double MainCpu,
	long WorkingSet, long Private, long Managed, int Collections, double Gap);
