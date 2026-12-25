using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class ConsoleInputSessionTests
{
	[Fact]
	public void Open_PrefillsSlashAndSetsOpen()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));

		session.Open();

		Assert.True(session.IsOpen);
		Assert.Equal("/", session.Input);
	}

	[Fact]
	public void Open_AsPlainChat_LeavesTheFieldEmpty()
	{
		// The other opener: Enter is ordinary chat, so the field starts empty. It is the same surface, and a line
		// that happens to begin with the prefix is still a command — the mode decides what is typed FOR the
		// player, never what the input can do.
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));

		session.Open(plainChat: true);

		Assert.True(session.IsOpen);
		Assert.Equal(string.Empty, session.Input);
	}

	[Fact]
	public void LiveSuggestions_ReturnsCurrentCompletionWithoutTab()
	{
		var session = CreateSession(
			new StubControl(),
			new StubCompletion(_ => [new CommandSuggestion("/help", CommandSuggestionHint.Command, Args: ["help"])], _ => null));

		session.Open();

		Assert.Contains(session.LiveSuggestions, s => s.Text == "/help");
		Assert.NotEmpty(session.LiveSuggestions);
	}

	[Fact]
	public void LiveSuggestions_AreEmptyWhenClosed()
	{
		var session = CreateSession(
			new StubControl(),
			new StubCompletion(_ => [new CommandSuggestion("/help")], _ => null));

		Assert.Empty(session.LiveSuggestions);
	}

	[Fact]
	public void Submit_ExecutesClearsAndKeepsConsoleOpen()
	{
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/help");

		Assert.True(session.Submit());
		Assert.Equal(["/help"], control.Executed);
		Assert.Equal(["/help"], session.History);
		Assert.True(session.IsOpen);
		Assert.Equal("", session.Input);
	}

	[Fact]
	public void Submit_OnAnEmptyLine_ExecutesNothingAndKeepsTheConsoleOpen()
	{
		// The executor's own contract, unchanged: Submit is "execute this line", and an empty line has nothing to execute. ENTER's rule is
		// SubmitOrClose — the pair is the point, so a future change cannot quietly make Submit close a prompt or make Enter execute nothing.
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open(plainChat: true); // NOT Open(): that opener pre-fills the command prefix, so the line would not be empty

		Assert.False(session.Submit());
		Assert.True(session.IsOpen);
		Assert.Empty(control.Executed);
	}

	[Fact]
	public void SubmitOrClose_OnAnEmptyLine_ClosesWithoutExecuting()
	{
		// Minecraft's Enter rule: an empty prompt is dismissed by Enter, not by reaching for the chat key again.
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open(plainChat: true); // an empty line only exists in a plain-chat opener or after the prefix is deleted

		Assert.True(session.SubmitOrClose());
		Assert.False(session.IsOpen);
		Assert.Empty(control.Executed);
		Assert.Equal("", session.Input);
	}

	[Fact]
	public void SubmitOrClose_OnWhitespaceOnly_ClosesAndExecutesNothing()
	{
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("   ");

		Assert.True(session.SubmitOrClose());
		Assert.False(session.IsOpen);
		Assert.Empty(control.Executed);
	}

	[Fact]
	public void SubmitOrClose_WithText_ExecutesClosesAndKeepsHistory()
	{
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/help");

		Assert.True(session.SubmitOrClose());
		Assert.Equal(["/help"], control.Executed);
		Assert.False(session.IsOpen);
		Assert.False(session.SubmitOrClose());
		session.Open();
		Assert.True(session.PreviousHistory());
		Assert.Equal("/help", session.Input);
	}

	[Fact]
	public void SubmitOrClose_WithRefusedCommand_ClosesAndRetainsFeedbackWithoutRepeating()
	{
		var control = new StubControl(accept: false);
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/nonsense");

		Assert.True(session.SubmitOrClose());
		Assert.False(session.IsOpen);
		Assert.Equal(["/nonsense"], control.Executed);
		Assert.Equal("Unknown command 'nonsense'.", Assert.Single(control.Lines).Text);

		Assert.False(session.SubmitOrClose());
		Assert.Equal(["/nonsense"], control.Executed);
		Assert.Single(control.Lines);
		session.Open();
		Assert.True(session.IsOpen);
		Assert.Equal("Unknown command 'nonsense'.", Assert.Single(control.Lines).Text);
	}

	[Fact]
	public void Escape_ClosesWithoutExecuting()
	{
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/help");

		Assert.True(session.Escape());
		Assert.False(session.IsOpen);
		Assert.Empty(control.Executed);
	}

	[Fact]
	public void History_UpAndDown_RestoresDraft()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/help");
		session.Submit();
		session.SetInput("/players");
		session.Submit();

		Assert.True(session.PreviousHistory());
		Assert.Equal("/players", session.Input);
		Assert.True(session.PreviousHistory());
		Assert.Equal("/help", session.Input);
		Assert.True(session.NextHistory());
		Assert.Equal("/players", session.Input);
		Assert.True(session.NextHistory());
		Assert.Equal("", session.Input);
	}

	[Fact]
	public void CommandHistory_SkipsChatInBothDirectionsAndRestoresTheDraftCursor()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("/help")], _ => null));
		session.Open(plainChat: true);
		foreach (var line in new[] { "/help", "hello", "/players", "ready" })
		{
			session.SetInput(line);
			Assert.True(session.Submit());
		}

		session.SetInput("draft", cursor: 2);
		Assert.True(session.PreviousCommand());
		Assert.Equal("/players", session.Input);
		Assert.False(session.MoveSelection(-1));
		Assert.True(session.PreviousCommand());
		Assert.Equal("/help", session.Input);
		Assert.True(session.NextCommand());
		Assert.Equal("/players", session.Input);
		Assert.True(session.NextCommand());
		Assert.Equal("draft", session.Input);
		Assert.Equal(2, session.Cursor);
		Assert.NotEmpty(session.DisplaySuggestions);
	}

	[Fact]
	public void CycleCompletion_CompletesCommandName()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("/help"), new CommandSuggestion("/whoami")], _ => null));
		session.Open();
		session.SetInput("/h");

		Assert.True(session.CycleCompletion());
		Assert.Equal("/help", session.Input);
	}

	[Fact]
	public void ReverseAndForwardTabs_ReplaceTheOriginalTokenAsOneUndoableEdit()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(prefix => prefix == "/kick Jo"
			? [new CommandSuggestion("John Doe"), new CommandSuggestion("Joan")] : [], _ => null));
		session.Open();
		session.SetInput("/kick Jox rest", cursor: 8);

		Assert.True(session.CycleCompletionBackwards());
		Assert.Equal("/kick Joan rest", session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/kick \"John Doe\" rest", session.Input);
		Assert.Equal("/kick \"John Doe\"".Length, session.Cursor);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/kick Joan rest", session.Input);
		Assert.True(session.Undo());
		Assert.Equal("/kick Jox rest", session.Input);
		Assert.Equal(8, session.Cursor);
		Assert.False(session.CanUndo);
	}

	[Theory]
	[InlineData(-1, "two", "one")]
	[InlineData(1, "one", "two")]
	public void ArrowPreviewThenTabAcceptsPreviewBeforeContinuingCycle(int direction, string preview, string next)
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("one"), new CommandSuggestion("two")], _ => null));
		session.Open();
		session.SetInput("/give @s ");

		Assert.True(session.MoveSelection(direction));
		Assert.Equal("/give @s " + preview, session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s " + preview, session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s " + next, session.Input);
	}

	[Fact]
	public void TheDrawnList_IsTheListTabWalks()
	{
		var calls = 0;
		var session = CreateSession(new StubControl(), new StubCompletion(_ => ++calls == 1
			? [new CommandSuggestion("waterbottle"), new CommandSuggestion("waterjug")]
			: [new CommandSuggestion("waterbottle")], _ => null));
		session.Open();
		session.SetInput("/give @s water");

		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s waterbottle", session.Input);

		// The screen keeps showing the list the cycle is walking, even though a fresh query for the completed token would answer one row.
		Assert.Equal(2, session.DisplaySuggestions.Count);
		Assert.Equal(0, session.SelectedSuggestionIndex);

		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s waterjug", session.Input);
		Assert.Equal(1, session.SelectedSuggestionIndex);
	}

	[Fact]
	public void MoveSelection_WalksTheDrawnListAndWraps()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("calm"), new CommandSuggestion("rough")], _ => null));
		session.Open();
		session.SetInput("/cmode survivor ");

		Assert.Equal(-1, session.SelectedSuggestionIndex);
		Assert.True(session.MoveSelection(1));
		Assert.Equal("/cmode survivor calm", session.Input);

		Assert.True(session.MoveSelection(1));
		Assert.Equal("/cmode survivor rough", session.Input);

		Assert.True(session.MoveSelection(1));
		Assert.Equal("/cmode survivor calm", session.Input);

		Assert.True(session.MoveSelection(-1));
		Assert.Equal("/cmode survivor rough", session.Input);
	}

	[Fact]
	public void CycleCompletion_AfterAPositionEndingSuggestion_RecomputesTheList()
	{
		// The user correction of 2026-10-31: after the opening brace the next Tab must complete the keys INSIDE the block, not walk the id list again.
		var calls = 0;
		var session = CreateSession(new StubControl(), new StubCompletion(_ => ++calls == 1
			? [new CommandSuggestion("casualties_unknown:waterbottle{", Verbatim: true) { ResetCycle = true }]
			: [new CommandSuggestion("casualties_unknown:waterbottle{Condition:", Verbatim: true) { ResetCycle = true }], _ => null));
		session.Open();
		session.SetInput("/give @s casualties_unknown:waterbottle");

		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s casualties_unknown:waterbottle{", session.Input);
		Assert.Equal(-1, session.SelectedSuggestionIndex);

		Assert.True(session.CycleCompletion());
		Assert.Equal("/give @s casualties_unknown:waterbottle{Condition:", session.Input);
	}

	[Fact]
	public void CycleCompletion_QuotesSpacedArgument()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("John Doe")], _ => null));
		session.Open();
		session.SetInput("/kick Jo");

		Assert.True(session.CycleCompletion());
		Assert.Equal("/kick \"John Doe\"", session.Input);
	}

	[Fact]
	public void AcceptSuggestion_Verbatim_InsertsAStateTokenWithoutQuoting()
	{
		var suggestion = new CommandSuggestion("waterbottle{Liquids:[{LiquidId:'water',Amount:500f}]}", Verbatim: true);
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [suggestion], _ => null));
		session.Open();
		session.SetInput("/give @p waterbottle{Liq");

		Assert.True(session.AcceptSuggestion(suggestion));

		Assert.Equal("/give @p " + suggestion.Text, session.Input);
	}

	[Fact]
	public void CycleCompletion_NoCandidates_ReturnsFalseAndKeepsInput()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/kick Jo");

		Assert.False(session.CycleCompletion());
		Assert.Equal("/kick Jo", session.Input);
	}

	[Fact]
	public void InsertChar_InsertsAtCursorAndMovesForward()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 1);

		session.InsertChar('X');

		Assert.Equal("aXbc", session.Input);
		Assert.Equal(2, session.Cursor);
	}

	[Fact]
	public void InsertChar_ThenUndo_RestoresPreviousInput()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 3);

		session.InsertChar('X');
		Assert.Equal("abcX", session.Input);
		Assert.True(session.Undo());
		Assert.Equal("abc", session.Input);
		Assert.True(session.CanRedo);
	}

	[Fact]
	public void Undo_ThenRedo_ReappliesChange()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 3);

		session.InsertChar('X');
		Assert.True(session.Undo());
		Assert.True(session.Redo());
		Assert.Equal("abcX", session.Input);
	}

	[Fact]
	public void Completion_ThenUndo_RestoresBeforeCompletion()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("kick")], _ => null));
		session.Open();
		session.SetInput("/k");

		session.CycleCompletion();
		Assert.Equal("/kick", session.Input);
		Assert.True(session.Undo());
		Assert.Equal("/k", session.Input);
	}

	[Fact]
	public void Backspace_DeletesBeforeCursor()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 2);

		Assert.True(session.Backspace());
		Assert.Equal("ac", session.Input);
		Assert.Equal(1, session.Cursor);
	}

	[Fact]
	public void MoveCursorLeftAndRight_AdjustsPosition()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 2);

		session.MoveCursorLeft();
		Assert.Equal(1, session.Cursor);
		session.MoveCursorRight();
		Assert.Equal(2, session.Cursor);
	}

	[Fact]
	public void BackspaceWord_DeletesWholeWordBeforeCursor()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("kick John", cursor: 9);

		Assert.True(session.BackspaceWord());
		Assert.Equal("kick ", session.Input);
		Assert.Equal(5, session.Cursor);
	}

	[Fact]
	public void DeleteWord_DeletesNextWordAfterCursor()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("kick John", cursor: 5);

		Assert.True(session.DeleteWord());
		Assert.Equal("kick ", session.Input);
		Assert.Equal(5, session.Cursor);
	}

	[Fact]
	public void MoveWordLeftAndRight_JumpsBetweenWords()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("kick John", cursor: 9);

		session.MoveWordLeft();
		Assert.Equal(5, session.Cursor);
		session.MoveWordRight();
		Assert.Equal(9, session.Cursor);
	}

	[Fact]
	public void SelectAll_HasSelectionAndSelectedText()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("help me");

		session.SelectAll();

		Assert.True(session.HasSelection);
		Assert.Equal("help me", session.SelectedText);
	}

	[Fact]
	public void InsertText_PasteReplacesSelectionAsOneLineWithoutSubmitting()
	{
		var control = new StubControl();
		var session = CreateSession(control, new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("say hello!");
		session.SetSelection(4, 9);

		session.InsertText("a\r\nb\tc\rd\ne");

		Assert.Equal("say a b c d e!", session.Input);
		Assert.Equal(session.Input.Length - 1, session.Cursor);
		Assert.False(session.HasSelection);
		Assert.Empty(control.Executed);
		Assert.True(session.Undo());
		Assert.Equal("say hello!", session.Input);
	}

	[Fact]
	public void DeleteSelection_ThenUndoRestoresCutTextAndActiveCursor()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("hello world", cursor: 5);
		session.MoveCursorLeft(extendSelection: true);
		session.MoveHome(extendSelection: true);

		Assert.Equal("hello", session.SelectedText);
		Assert.True(session.DeleteSelection());
		Assert.Equal(" world", session.Input);
		Assert.True(session.Undo());
		Assert.Equal("hello world", session.Input);
		Assert.Equal(0, session.Cursor);
		Assert.True(session.Redo());
		Assert.Equal(" world", session.Input);
	}

	[Fact]
	public void MoveCursorRight_WithShiftExtendsSelection()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("abc", cursor: 1);

		session.MoveCursorRight(extendSelection: true);

		Assert.True(session.HasSelection);
		Assert.Equal("b", session.SelectedText);
	}

	[Fact]
	public void CycleCompletion_ReplacesTokenAtCursorPreservingSuffix()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("John Doe")], _ => null));
		session.Open();
		session.SetInput("/kick Jo rest", cursor: 7);

		Assert.True(session.CycleCompletion());
		Assert.Equal("/kick \"John Doe\" rest", session.Input);
	}

	[Fact]
	public void AcceptSuggestion_CompletesAKeyWithoutDuplicatingTheColonOrDroppingOtherFields()
	{
		const string completed = "casualties_unknown:waterbottle{Condition:";
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [], _ => null));
		session.Open();
		session.SetInput("/give @s casualties_unknown:waterbottle{Conxx:1f,Favourited:true} 2", cursor: "/give @s casualties_unknown:waterbottle{Con".Length);

		Assert.True(session.AcceptSuggestion(new CommandSuggestion(completed, Verbatim: true)));
		Assert.Equal("/give @s " + completed + "1f,Favourited:true} 2", session.Input);
		Assert.Equal("/give @s ".Length + completed.Length, session.Cursor);
	}

	[Fact]
	public void AcceptSuggestion_AppliesSpecificCandidateAndClearsList()
	{
		var session = CreateSession(new StubControl(), new StubCompletion(_ => [new CommandSuggestion("/help", CommandSuggestionHint.Command, Args: ["help"])], _ => null));
		session.Open();
		session.SetInput("/h");

		Assert.True(session.AcceptSuggestion(new CommandSuggestion("/help", CommandSuggestionHint.Command, Args: ["help"])));
		Assert.Equal("/help", session.Input);
		Assert.Empty(session.CompletionSuggestions);
	}

	[Fact]
	public void RealCompletion_HintForAnIncompleteLine()
	{
		var (host, _) = TestNode.CreatePair(1001, 2001, 9001);
		var control = host.Services.GetRequiredService<ICommandControl>();
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var session = new ConsoleInputSession(control, completion);

		session.Open();
		// The hint is a key and its arguments, so the reader's client renders the sentence; a line the list already explains stays quiet.
		Assert.Null(session.Hint);
		session.SetInput("/nonsense");
		Assert.NotNull(session.Hint);
		Assert.Equal("console.hint.unknown_command", session.Hint!.Key);
	}

	internal static ConsoleInputSession WithSuggestions(Func<string, IReadOnlyList<CommandSuggestion>> suggest) =>
		new(new StubControl(), new StubCompletion(suggest, _ => null));

	private static ConsoleInputSession CreateSession(ICommandControl control, ICommandCompletionSource completion) =>
		new(control, completion);

	private sealed class StubControl(bool accept = true) : ICommandControl
	{
		private readonly List<ConsoleLine> _lines = [];

		internal List<string> Executed { get; } = [];

		public IReadOnlyList<ConsoleLine> Lines => _lines;
		public IReadOnlyList<ConsoleLine> Activity => [];

		public bool TryExecute(string input)
		{
			Executed.Add(input);
			if (!accept)
			{
				_lines.Add(new ConsoleLine(ConsoleLineKind.Error, "Unknown command 'nonsense'.", 0));
			}

			return accept;
		}

		public void Clear()
		{
		}

		public void Dispose()
		{
		}
	}

	private sealed class StubCompletion(Func<string, IReadOnlyList<CommandSuggestion>> suggest, Func<string, CommandHint?> hint) : ICommandCompletionSource
	{
		private readonly Func<string, IReadOnlyList<CommandSuggestion>> _suggest = suggest;
		private readonly Func<string, CommandHint?> _hint = hint;

		public IReadOnlyList<CommandSpec> Commands => [];

		public IReadOnlyList<CommandSuggestion> Suggest(string input) => _suggest(input);

		public CommandHint? GetHint(string input, int? cursor = null) => _hint(input.Substring(0, cursor ?? input.Length));
	}
}
