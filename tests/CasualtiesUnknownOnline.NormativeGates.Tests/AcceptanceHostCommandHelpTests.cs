using System;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptanceHostCommandHelpTests
{
	[Theory]
	[InlineData("-h")]
	[InlineData("--help")]
	public void SubcommandHelpReturnsBeforeCommandDispatch(string flag)
	{
		var source = RepositoryPaths.ReadText("tools/acceptance/host/Program.cs");
		var helpBranch = source.IndexOf("if (rest.Any(argument => argument is \"-h\" or \"--help\"))", StringComparison.Ordinal);
		var dispatch = source.IndexOf("return command switch", StringComparison.Ordinal);

		Assert.True(helpBranch >= 0, $"{flag} must be recognized for every subcommand");
		Assert.True(dispatch > helpBranch, "help must return before command dispatch can perform side effects");
		Assert.Contains("PrintCommandHelp(command);", source[helpBranch..dispatch], StringComparison.Ordinal);
		Assert.Contains("return 0;", source[helpBranch..dispatch], StringComparison.Ordinal);
	}

	[Fact]
	public void LaunchHelpUsesTheLaunchCommandUsage()
	{
		var source = RepositoryPaths.ReadText("tools/acceptance/host/Program.cs");

		Assert.Contains("\"launch\" => LaunchCommand.Usage", source, StringComparison.Ordinal);
	}
}
