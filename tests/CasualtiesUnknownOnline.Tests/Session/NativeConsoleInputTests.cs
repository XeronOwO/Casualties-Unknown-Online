using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class NativeConsoleInputTests
{
	[Theory]
	[InlineData("bind", false)]
	[InlineData("repeat", false)]
	[InlineData("addcustomcommand", false)]
	[InlineData("removecustomcommand", false)]
	[InlineData("alert", false)]
	[InlineData("copylog", false)]
	[InlineData("echo", false)]
	[InlineData("errorlogging", false)]
	[InlineData("freecam", false)]
	[InlineData("log", false)]
	[InlineData("loglocale", false)]
	[InlineData("music", false)]
	[InlineData("openfolder", false)]
	[InlineData("playsound", false)]
	[InlineData("setconsolecolor", false)]
	[InlineData("setconsoleheight", false)]
	[InlineData("ui", false)]
	[InlineData("localalias", true)]
	public void NativeConsole_PreservesLocalCommandsWithoutCUOCommandConflict(string name, bool isConfiguredNativeAlias)
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var input = new NativeConsoleInput();
		input.Bind(host.Services.GetRequiredService<ICommandControl>());

		Assert.True(input.ShouldRunNativeLocalCommand(name, isConfiguredNativeAlias));
	}

	[Fact]
	public void NativeConsole_UnregisteredCustomNameDoesNotRunAnUnverifiedNativeDelegate()
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var input = new NativeConsoleInput();
		input.Bind(host.Services.GetRequiredService<ICommandControl>());

		Assert.False(input.ShouldRunNativeLocalCommand("unverified", isConfiguredNativeAlias: false));
	}

	[Theory]
	[InlineData("coagulate")]
	[InlineData("spawn")]
	[InlineData("saveandquit")]
	[InlineData("timescale")]
	[InlineData("setbodyfield")]
	[InlineData("nukeplayerprefs")]
	[InlineData("talk")]
	[InlineData("fullbright")]
	[InlineData("plushies")]
	public void NativeConsole_StateChangingOrUnclassifiedCommandCannotRunItsNativeDelegate(string name)
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var input = new NativeConsoleInput();
		input.Bind(host.Services.GetRequiredService<ICommandControl>());

		Assert.False(input.ShouldRunNativeLocalCommand(name, isConfiguredNativeAlias: false));
	}

	[Theory]
	[InlineData("help", false)]
	[InlineData("?", false)]
	[InlineData("list", false)]
	[InlineData("teleport", false)]
	[InlineData("heal", true)]
	public void NativeConsole_CUOCommandsAndAliasesKeepDispatcherPriority(string name, bool isConfiguredNativeAlias)
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var input = new NativeConsoleInput();
		input.Bind(host.Services.GetRequiredService<ICommandControl>());

		Assert.False(input.ShouldRunNativeLocalCommand(name, isConfiguredNativeAlias));
	}

	[Fact]
	public void NativeConsole_HiddenHostOnlyNameCannotBeClaimedByNativeAlias()
	{
		var (_, member) = CommandConsoleTestSession.CreateSession();
		var input = new NativeConsoleInput();
		input.Bind(member.Services.GetRequiredService<ICommandControl>());

		Assert.False(input.ShouldRunNativeLocalCommand("kick", isConfiguredNativeAlias: true));
	}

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
