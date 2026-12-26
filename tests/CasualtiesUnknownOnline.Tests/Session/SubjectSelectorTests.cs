using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class SubjectSelectorTests
{
	[Theory]
	[InlineData("@a")]
	[InlineData("@s")]
	[InlineData("@e")]
	[InlineData("@p")]
	[InlineData("@r")]
	public void ACompletedSelectorOffersAnOptionalBracketAndAllThreeKinds(string selector)
	{
		var (host, _) = CreateSession();
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		var bare = "/heal " + selector;
		using var prompt = ConsoleInputSessionTests.WithSuggestions(host.Services.GetRequiredService<ICommandCompletionSource>().Suggest);
		prompt.Open();
		prompt.SetInput(bare);
		Assert.Contains(prompt.ShowMenu(7).Rows, row => row.DisplayText == "[");
		Assert.True(prompt.SubmitOrClose());
		Assert.Equal(bare, Assert.Single(prompt.History));

		var line = "/give " + selector;
		editor.SetInput(line + " bandage", line.Length);
		var open = Assert.Single(editor.ShowMenu(7).Rows, x => x.DisplayText == "[");
		Assert.True(editor.CycleCompletion());
		Assert.Equal(line + "[ bandage", editor.Input);
		var kind = Assert.Single(editor.ShowMenu(7).Rows, x => x.DisplayText == "kind=");
		Assert.True(editor.AcceptSuggestion(kind));
		Assert.Equal(["exp", "milky", "dune"], editor.DisplaySuggestions.Select(s => s.DisplayText));
		Assert.True(editor.AcceptSuggestion(editor.DisplaySuggestions[1]));
		Assert.True(editor.CycleCompletion());
		Assert.Equal(line + "[kind=milky] bandage", editor.Input);
		Assert.Empty(editor.DisplaySuggestions);
		editor.SetInput(line + "[kind=dune] bandage", line.Length);
		Assert.True(editor.AcceptSuggestion(open));
		Assert.Equal(line + "[kind=dune] bandage", editor.Input);
		Assert.Equal(line.Length + 1, editor.Cursor);
	}

	[Fact]
	public void KeyboardCyclingKeepsEveryBaseAndAnActionForTheCurrentOne()
	{
		var (host, _) = CreateSession();
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput("/heal @");
		foreach (var id in new[] { "@a", "@p", "@s", "@e", "@r", "@a" })
		{
			Assert.True(editor.CycleCompletion());
			Assert.Equal("/heal " + id, editor.Input);
			var option = Assert.Single(editor.ShowMenu(7).Rows, x => x.DisplayText == "[");
			Assert.Equal(id + "[", option.Text);
		}
		Assert.True(editor.CycleCompletionBackwards());
		Assert.Equal("/heal @r", editor.Input);
		Assert.True(editor.MoveSelection(1));
		Assert.True(editor.CycleCompletion());
		Assert.Equal("/heal @r[", editor.Input);
		Assert.Contains(editor.DisplaySuggestions, x => x.Text == "@r[kind=");
	}

	[Fact]
	public void MouseChoiceExposesTheSameContinuationWithoutChangingTheTarget()
	{
		var (host, _) = CreateSession();
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput("/tp @a @");
		Assert.True(editor.AcceptSuggestion(editor.ShowMenu(7).Rows.Single(x => x.Text == "@s")));
		Assert.Equal("/tp @a @s", editor.Input);
		Assert.True(editor.AcceptSuggestion(editor.ShowMenu(7).Rows.Single(x => x.DisplayText == "[")));
		Assert.Equal("/tp @a @s[", editor.Input);
	}

	[Fact]
	public void SubjectSelectionUsesBodiesBeforeSortLimitOrNearestAndSkipsAnUnknownKind()
	{
		CommandSelectorResolver.Target[] targets =
		[
			new(1, true, default, "Milky", 0),
			new(2, false, new(5, 0), "Exp", 1),
			new(3, false, new(2, 0), "Dune", 1),
			new(4, false, new(7, 0), "Other", 2),
			new(5, false, new(1, 0), "Unconfirmed"),
		];
		Assert.Equal([1UL], CommandSelectorResolver.Resolve("@a[kind=exp]", targets));
		Assert.Equal([2UL, 3UL], CommandSelectorResolver.Resolve("@e[kind=MilKy]", targets));
		Assert.Equal([3UL], CommandSelectorResolver.Resolve("@p[kind=milky]", targets));
		Assert.Equal([2UL], CommandSelectorResolver.Resolve("@a[type=player,kind=milky,sort=furthest,limit=1]", targets));
		Assert.Equal([4UL], CommandSelectorResolver.Resolve("@r[kind=dune,distance=5..]", targets));
		Assert.Equal([1UL], CommandSelectorResolver.Resolve("@s[kind=exp]", targets));
		Assert.Empty(CommandSelectorResolver.Resolve("@s[kind=dune]", targets));
		Assert.Empty(CommandSelectorResolver.Resolve("@a[kind=unknown]", targets));
		Assert.Equal(5, CommandSelectorResolver.Resolve("@a", targets).Count);
	}

	[Fact]
	public void RelayedSelectorsKeepTheRequesterAsSelfWhenTheHostHasAnotherBody()
	{
		var (host, _) = CreateSession();
		SeedHostEntities(host, GuestId, 3);
		var entities = host.Services.GetRequiredService<IEntitySyncControl>();
		entities.LocalPlayer.SubjectIndex = 2;
		entities.GetRemotePlayer(GuestId)!.SubjectIndex = 1;
		var players = CommandPlayerTargets.Read(host.Session, entities, GuestId);
		Assert.Equal([GuestId], CommandSelectorResolver.Resolve("@s[kind=milky]", players));
		Assert.Equal([HostId], CommandSelectorResolver.Resolve("@a[kind=dune]", players));
		Assert.Empty(CommandSelectorResolver.Resolve("@s[kind=dune]", players));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void EndingAWorldOrSessionForgetsThePreviousSubject(bool session)
	{
		var (host, _) = CreateSession();
		var entities = host.Services.GetRequiredService<EntitySyncService>();
		entities.LocalPlayer.SubjectIndex = 1;
		if (session)
		{
			entities.ResetSessionState();
		}
		else
		{
			entities.EndEntitySync();
		}
		Assert.True(entities.LocalPlayer.SubjectIndex < 0);
	}

	[Theory]
	[InlineData("other")]
	[InlineData("0")]
	[InlineData("exp,kind=milky")]
	[InlineData("")]
	public void InvalidKindsDoNotExpandToEveryone(string bad) =>
		Assert.False(CommandSelectorFilterParser.TryParse("kind=" + bad, out _));
}
