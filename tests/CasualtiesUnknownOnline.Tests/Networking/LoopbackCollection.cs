using Xunit;

namespace CasualtiesUnknownOnline.Tests.Networking;

/// <summary>Keep real TCP completion callbacks out of the parallel suite's busiest period.
/// Exercise the production connection deadline without sharing the test host with CPU-heavy cases.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LoopbackCollection
{
	public const string Name = "Loopback";
}
