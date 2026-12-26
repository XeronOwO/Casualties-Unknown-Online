using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public sealed class CommandConsolePlayerCompletionTests
{
	[Theory]
	[InlineData("/give ")]
	[InlineData("/data get ")]
	[InlineData("/heal ")]
	[InlineData("/kill ")]
	[InlineData("/spectate ")]
	[InlineData("/tp ")]
	[InlineData("/tp @s ")]
	[InlineData("/noclip ")]
	[InlineData("/unchipped true ")]
	[InlineData("/unchipped false ")]
	public void SelectorCompletesTheSameQuotedPlayerThatExecutionFinds(string command)
	{
		var (host, _) = CreateSession();
		SeedHostEntities(host, GuestId, 3);
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "Kim, [Lee]";
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput(command + "@a[name=Ki");
		Assert.True(editor.CycleCompletion());
		Assert.Equal(command + "@a[name=\"Kim, [Lee]\"", editor.Input);
		Assert.True(editor.CycleCompletion());
		Assert.Equal(command + "@a[name=\"Kim, [Lee]\"]", editor.Input);
		var token = CommandLineTokenizer.Tokenize(editor.Input)[^1];
		Assert.Equal([GuestId], host.Services.GetRequiredService<ItemDataTargets>().ResolveOwners(token.Text, out _));
	}

	[Theory]
	[InlineData("/give ")]
	[InlineData("/data get ")]
	[InlineData("/heal ")]
	[InlineData("/kill ")]
	[InlineData("/spectate ")]
	[InlineData("/tp ")]
	[InlineData("/tp @s ")]
	[InlineData("/noclip ")]
	[InlineData("/unchipped true ")]
	[InlineData("/unchipped false ")]
	public void OneCompletionInsertsUniqueNicknameInEverySelectorSlot(string command)
	{
		var (host, _) = CreateSession();
		SeedHostEntities(host, GuestId, 3);
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "Kim Lee";
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput(command + "Ki");

		Assert.True(editor.CycleCompletion());
		Assert.Equal(command + "\"Kim Lee\"", editor.Input);
		Assert.Equal([GuestId], host.Services.GetRequiredService<ItemDataTargets>().ResolveOwners("\"Kim Lee\"", out _));
	}

	[Theory]
	[InlineData("/give ", "Kim Lee", "Ki", "\"Kim Lee\"")]
	[InlineData("/data get ", "Jo \"Q\"\\Lee", "\"Jo ", "\"Jo \\\"Q\\\"\\\\Lee\"")]
	[InlineData("/heal ", "Mira", "Mi", "Mira")]
	[InlineData("/kill ", "@a", "\"@", "\"@a\"")]
	[InlineData("/spectate ", "off", "\"of", "\"off\"")]
	[InlineData("/give ", "1001", "\"100", "\"1001\"")]
	public void OneCompletionInsertsALiteralPlayer(string command, string name, string prefix, string expected)
	{
		var (host, _) = CreateSession();
		SeedHostEntities(host, GuestId, 3);
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = name;
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput(command + prefix);
		Assert.True(editor.CycleCompletion());
		Assert.Equal(command + expected, editor.Input);
		Assert.Equal([GuestId], host.Services.GetRequiredService<ItemDataTargets>().ResolveOwners(expected, out _));
	}

	[Fact]
	public void LocalPersonaIsSelectableWithoutARemoteRosterRow()
	{
		var (host, _) = CreateSession();
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var choice = Assert.Single(completion.Suggest("/heal @a[name=player-100"));
		Assert.Equal("player-1001 (1001)", choice.DisplayText);
		Assert.Equal([HostId], host.Services.GetRequiredService<ItemDataTargets>().ResolveOwners(choice.Text + "]", out _));
	}
}
