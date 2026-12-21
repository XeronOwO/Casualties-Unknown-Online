using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class NativeConsoleInputTests
{
	[Fact]
	public void NativeHelp_UsesTheSharedCommandServiceAndMirrorsItsReply()
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var control = host.Services.GetRequiredService<ICommandControl>();
		var input = new NativeConsoleInput();
		var output = new List<string>();
		input.Bind(control);
		input.BindNativeOutput(output.Add);

		Assert.True(input.Execute(["help", "tp"]));

		var line = Assert.Single(output);
		Assert.Contains("/tp", line);
		Assert.Equal(control.Lines[^1].Text, line);
	}

	[Fact]
	public void MemberNativeConsole_PreservesHostOnlyRefusalAndMirrorsIt()
	{
		var (_, guest) = CommandConsoleTestSession.CreateSession();
		var control = guest.Services.GetRequiredService<ICommandControl>();
		var input = new NativeConsoleInput();
		var output = new List<string>();
		input.Bind(control);
		input.BindNativeOutput(output.Add);

		Assert.False(input.Execute(["kick", "1001"]));

		Assert.Equal("console.command.host_only", control.Lines[^1].Key);
		Assert.Equal(control.Lines[^1].Text, Assert.Single(output));
	}
}
