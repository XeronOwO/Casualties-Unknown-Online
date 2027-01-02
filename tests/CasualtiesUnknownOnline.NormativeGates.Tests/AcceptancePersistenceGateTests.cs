using System;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptancePersistenceGateTests
{
	[Fact]
	public void AcceptanceLaunch_RequiresTheQuietProfileBeforeStartingClients()
	{
		var launcher = RepositoryPaths.ReadText("tools/acceptance/host/ClientLauncher.cs");
		var preflight = RepositoryPaths.ReadText("tools/acceptance/host/PreflightCommand.cs");
		var plugin = RepositoryPaths.ReadText("src/CasualtiesUnknownOnline.Acceptance/AcceptancePlugin.cs");
		var check = launcher.IndexOf("PreflightCommand.LaunchProfileIssue(_options.GameDir)", StringComparison.Ordinal);
		Assert.True(check >= 0 && check < launcher.IndexOf("RestartNamed();", StringComparison.Ordinal));
		Assert.Contains("LaunchProfileIssue(client.Boxed ? client.Root : _options.GameDir)", launcher, StringComparison.Ordinal);
		Assert.Contains("CasualtiesUnknownOnline.Acceptance.dll", preflight, StringComparison.Ordinal);
		Assert.Contains("LaunchSettings.Install(", plugin, StringComparison.Ordinal);
		Assert.DoesNotContain("Try(\"the launch settings\"", plugin, StringComparison.Ordinal);
		Assert.Contains("UnityApplication.Quit(", plugin, StringComparison.Ordinal);
	}

	[Fact]
	public void AcceptanceLaunchSettings_SuppressNativeConsoleConfigWrites()
	{
		var source = RepositoryPaths.ReadText("src/CasualtiesUnknownOnline.Acceptance/LaunchSettings.cs");

		var acceptanceGuard = source.IndexOf("Array.IndexOf(args, \"-cuo-acceptance\")", StringComparison.Ordinal);
		var consoleSavePatch = source.IndexOf("AccessTools.Method(typeof(ConsoleScript), \"WriteConsoleSettings\")", StringComparison.Ordinal);
		Assert.True(acceptanceGuard >= 0 && consoleSavePatch > acceptanceGuard,
			"native console settings writes must be suppressed only after the acceptance launch guard");
		Assert.Contains("prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(SkipSave))", source, StringComparison.Ordinal);
		Assert.Contains("native console settings", source, StringComparison.Ordinal);
	}
}
