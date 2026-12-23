using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptancePersistenceGateTests
{
	[Fact]
	public void AcceptanceLaunchSettings_SuppressNativeConsoleConfigWrites()
	{
		var source = RepositoryPaths.ReadText("src/CasualtiesUnknownOnline.Acceptance/LaunchSettings.cs");

		var acceptanceGuard = source.IndexOf("Array.IndexOf(args, \"-cuo-acceptance\")", System.StringComparison.Ordinal);
		var consoleSavePatch = source.IndexOf("AccessTools.Method(typeof(ConsoleScript), \"WriteConsoleSettings\")", System.StringComparison.Ordinal);
		Assert.True(acceptanceGuard >= 0 && consoleSavePatch > acceptanceGuard,
			"native console settings writes must be suppressed only after the acceptance launch guard");
		Assert.Contains("prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(SkipSave))", source, System.StringComparison.Ordinal);
		Assert.Contains("native console settings", source, System.StringComparison.Ordinal);
	}
}
