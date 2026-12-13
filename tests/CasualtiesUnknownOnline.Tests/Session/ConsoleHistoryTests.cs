using System;
using System.IO;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleHistoryTests
{
	[Fact]
	public void RestartRecallsOnlyReviewedCommandsAndClearSurvivesRestart()
	{
		var path = Path.Combine(Path.GetTempPath(), $"cuo-history-{Guid.NewGuid():N}.txt");
		var store = new ConsoleHistoryFile(path, NullLogger<ConsoleHistoryFile>.Instance);
		try
		{
			var history = new ConsoleHistory(store);
			history.Record("/help");
			history.Record("/help");
			history.Record("hello");
			history.Record("/cping private");
			history.Record("/msg friend secret");
			history.Record("/give @s bandage");
			history.Record("/help\nsecond line");
			Assert.Equal(6, history.Entries.Count);
			Assert.Equal(["/help", "/give @s bandage"], File.ReadAllLines(path));
			var restored = new ConsoleHistory(store);
			Assert.Equal(["/help", "/give @s bandage"], restored.Entries);
			Assert.True(restored.Clear());
			Assert.Empty(new ConsoleHistory(store).Entries);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void FailedWriteKeepsRecallAvailableAndDoesNotClaimToClearTheFile()
	{
		var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing", "history.txt");
		var history = new ConsoleHistory(new ConsoleHistoryFile(path, NullLogger<ConsoleHistoryFile>.Instance));
		history.Record("/help");
		Assert.Equal("/help", Assert.Single(history.Entries));
		Assert.False(history.Clear());
		Assert.Empty(history.Entries);
	}

	[Fact]
	public void ClearOutputAndClearRecallAreIndependentAndNeverReannounceHistory()
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var session = host.Services.GetRequiredService<ConsoleInputSession>();
		var console = host.Services.GetRequiredService<ICommandControl>();
		session.Open();
		foreach (var line in new[] { "/help", "chat", "/clear", "/history" })
		{
			session.SetInput(line);
			Assert.True(session.Submit());
		}

		Assert.Equal(["/help", "chat", "/clear"], session.History);
		Assert.Equal(2, console.Lines.Count);
		Assert.All(console.Lines, line => Assert.False(line.Notifiable));
		Assert.Equal("/help", console.Lines[0].Text);
		session.SetInput("/history cl");
		Assert.True(session.CycleCompletion());
		Assert.Equal("/history clear", session.Input);
		Assert.True(session.Submit());
		Assert.Empty(session.History);
		Assert.False(session.PreviousHistory());
		Assert.Equal("console.history.cleared", console.Lines[2].Key);
	}

	[Fact]
	public void RecallIsBoundedAndSkipsOnlyAdjacentRepeats()
	{
		var history = new ConsoleHistory();
		for (var i = 0; i <= ConsoleHistory.Capacity; i++)
		{
			history.Record($"/help {i}");
			history.Record($"/help {i}");
		}

		Assert.Equal(ConsoleHistory.Capacity, history.Entries.Count);
		Assert.Equal("/help 1", history.Entries[0]);
	}
}
