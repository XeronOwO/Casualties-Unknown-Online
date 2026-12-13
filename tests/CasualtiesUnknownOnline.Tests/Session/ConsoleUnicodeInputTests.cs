using System;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public class ConsoleUnicodeInputTests
{
	private const string Supplementary = "\U00020000";
	private const string Accent = "e\u0301";

	[Theory]
	[InlineData(Supplementary)]
	[InlineData(Accent)]
	[InlineData("a\u0327\u0301")]
	[InlineData("\u304b\u3099")]
	public void NavigationAndDeletion_TreatEachTextElementAsOneUnit(string element)
	{
		var editor = new ConsoleInputEditor();
		var text = "a" + element + "b";
		editor.SetInput(text, 1);
		editor.MoveCursorRight();
		Assert.Equal(1 + element.Length, editor.Cursor);
		editor.MoveCursorLeft(extendSelection: true);
		Assert.Equal(element, editor.SelectedText);
		editor.MoveCursorRight();
		Assert.False(editor.HasSelection);
		Assert.True(editor.Backspace());
		Assert.Equal("ab", editor.Input);
		Assert.Equal(1, editor.Cursor);

		editor.SetInput(text, 1);
		Assert.True(editor.Delete());
		Assert.Equal("ab", editor.Input);
		Assert.Equal(1, editor.Cursor);
	}

	[Theory]
	[InlineData(2, 4, 5)]
	[InlineData(4, 2, 1)]
	public void PartialSelection_ExpandsToWholeElementsAndKeepsItsDirection(int start, int end, int expectedCursor)
	{
		var editor = new ConsoleInputEditor();
		editor.SetInput("a" + Supplementary + Accent + "b", cursor: 2);
		Assert.Equal(1, editor.Cursor);
		editor.SetSelection(start, end);
		Assert.Equal(expectedCursor, editor.Cursor);
		Assert.Equal(Supplementary + Accent, editor.SelectedText);
		editor.InsertText("x");
		Assert.Equal("axb", editor.Input);
		Assert.Equal(2, editor.Cursor);
	}

	[Fact]
	public void RestoreState_RemovesInvalidUnitsAndSnapsTheAdjustedCursorToACompletePrefix()
	{
		var editor = new ConsoleInputEditor();
		editor.RestoreState("a\ud800" + Supplementary + Accent, cursor: 3);
		Assert.Equal("a" + Supplementary + Accent, editor.Input);
		Assert.Equal(1, editor.Cursor);
		editor.SetCursor(4);
		Assert.Equal(3, editor.Cursor);
	}

	[Fact]
	public void InsertingBeforeACombiningMark_LeavesTheCaretAfterTheCombinedElement()
	{
		var editor = new ConsoleInputEditor();
		editor.SetInput("\u0301z", cursor: 0);
		editor.InsertChar('e');
		Assert.Equal(Accent + "z", editor.Input);
		Assert.Equal(2, editor.Cursor);
		Assert.True(editor.Backspace());
		Assert.Equal("z", editor.Input);
	}

	[Fact]
	public void HitTesting_MeasuresOnlyCompletePrefixesAndPicksTheNearestBoundary()
	{
		var editor = new ConsoleInputEditor();
		editor.SetInput("a" + Supplementary + Accent);
		static float Width(int offset) => offset switch
		{
			0 => 0f,
			1 => 5f,
			3 => 25f,
			5 => 33f,
			_ => throw new InvalidOperationException("The measured prefix split a text element."),
		};

		Assert.Equal(0, editor.CursorAtX(-5f, Width));
		Assert.Equal(1, editor.CursorAtX(14.9f, Width));
		Assert.Equal(3, editor.CursorAtX(15f, Width));
		Assert.Equal(3, editor.CursorAtX(28.9f, Width));
		Assert.Equal(5, editor.CursorAtX(29f, Width));
		Assert.Equal(5, editor.CursorAtX(100f, Width));
	}

	[Fact]
	public void ShiftWordNavigation_KeepsTheOriginalAnchorAsItCrossesTheCaret()
	{
		var session = OpenChat();
		session.SetInput("one " + Supplementary + Accent + " two", cursor: 4);
		session.MoveWordRight(extendSelection: true);
		Assert.Equal(Supplementary + Accent, session.SelectedText);
		session.MoveWordRight(extendSelection: true);
		Assert.Equal(Supplementary + Accent + " two", session.SelectedText);
		session.MoveWordLeft(extendSelection: true);
		session.MoveWordLeft(extendSelection: true);
		Assert.False(session.HasSelection);
		session.MoveWordLeft(extendSelection: true);
		Assert.Equal("one ", session.SelectedText);
		Assert.True(session.DeleteWord());
		Assert.Equal(Supplementary + Accent + " two", session.Input);
	}

	[Fact]
	public void WordDeletion_SkipsWhitespaceWithItsAttachedMark()
	{
		var editor = new ConsoleInputEditor();
		const string line = "left \u0301" + Supplementary + Accent;
		editor.SetInput(line, cursor: 4);
		Assert.True(editor.DeleteWord());
		Assert.Equal("left", editor.Input);
		editor.SetInput(line, cursor: 6);
		Assert.True(editor.BackspaceWord());
		Assert.Equal(Supplementary + Accent, editor.Input);
	}

	[Fact]
	public void TwoKeyDownEvents_ReplaceSelectionAsOneUndoableCharacter()
	{
		var session = OpenChat();
		session.SetInput("abc");
		session.SetSelection(2, 1);
		session.InsertChar(Supplementary[0]);
		session.InsertChar('\0');
		Assert.Equal("abc", session.Input);
		Assert.Equal("b", session.SelectedText);
		Assert.False(session.CanUndo);
		session.InsertChar(Supplementary[1]);
		Assert.Equal("a" + Supplementary + "c", session.Input);
		Assert.Equal(3, session.Cursor);
		Assert.True(session.Undo());
		Assert.Equal("abc", session.Input);
		Assert.Equal(1, session.Cursor);
		Assert.False(session.CanUndo);
		Assert.True(session.Redo());
		Assert.Equal("a" + Supplementary + "c", session.Input);
	}

	[Fact]
	public void NavigationAndReopening_CancelAnIncompleteSurrogatePair()
	{
		var session = OpenChat();
		session.SetInput("ab");
		session.InsertChar(Supplementary[0]);
		session.MoveCursorLeft();
		session.InsertChar(Supplementary[1]);
		Assert.Equal("ab", session.Input);
		Assert.False(session.CanUndo);
		session.InsertChar(Supplementary[0]);
		session.Close();
		session.Open(plainChat: true);
		session.InsertChar(Supplementary[1]);
		Assert.Empty(session.Input);
		Assert.False(session.CanUndo);
	}

	[Fact]
	public void Paste_DropsStraySurrogatesAndControlsWithoutErasingSelectionOrRedoOnAnEmptyEdit()
	{
		var session = OpenChat();
		session.SetInput("old");
		session.SelectAll();
		session.InsertText("\ud800A\u001b\u2028\u2029\udfff" + Supplementary + "\r\n" + Accent);
		Assert.Equal("A  " + Supplementary + " " + Accent, session.Input);
		Assert.True(session.Undo());
		session.SelectAll();
		session.InsertText("\udc00\ud800\0");
		Assert.Equal("old", session.SelectedText);
		Assert.False(session.CanUndo);
		Assert.True(session.Redo());
		Assert.Equal("A  " + Supplementary + " " + Accent, session.Input);
	}

	private static ConsoleInputSession OpenChat()
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var session = host.Services.GetRequiredService<ConsoleInputSession>();
		session.Open(plainChat: true);
		return session;
	}
}
