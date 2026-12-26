using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Local editing, submitted history and the one suggestion list shared by keys and pointer.</summary>
public sealed class ConsoleInputSession : ISessionReset, IDisposable
{
	private readonly ICommandControl _control;
	private readonly ICommandCompletionSource _completion;
	private readonly ISessionControl? _session;
	private readonly ConsoleInputEditor _editor = new();
	private readonly ConsoleEditHistory _editHistory = new();
	private readonly ConsoleCompletionMenu _menu = new();
	private readonly ConsoleHistory _history;
	private (string Text, int Cursor) _draft;
	private int _historyIndex = -1;
	private IReadOnlyList<CommandSuggestion> _cycle = [];
	private (string Text, int Cursor) _cycleOrigin;
	private bool _preview;
	private int _filterRow = -1;

	public ConsoleInputSession(ICommandControl control, ICommandCompletionSource completion, ConsoleHistory? history = null, ISessionControl? session = null)
	{
		_control = control;
		_completion = completion;
		_history = history ?? new ConsoleHistory();
		_session = session;
		if (_session is not null)
		{
			_session.SessionEnded += ResetSessionState;
		}
	}

	public void ResetSessionState() => Close();

	public void Dispose()
	{
		if (_session is not null)
		{
			_session.SessionEnded -= ResetSessionState;
		}
	}

	public bool IsOpen { get; private set; }

	public event Action? Closed;

	public string Input => _editor.Input;

	public int Cursor => _editor.Cursor;

	public int SelectionStart => _editor.SelectionStart;

	public int SelectionEnd => _editor.SelectionEnd;

	public bool HasSelection => _editor.HasSelection;

	public string SelectedText => _editor.SelectedText;

	public IReadOnlyList<string> History => _history.Entries;

	public bool CanUndo => _editHistory.CanUndo;

	public bool CanRedo => _editHistory.CanRedo;

	public IReadOnlyList<CommandSuggestion> CompletionSuggestions => _cycle;

	public IReadOnlyList<string> CompletionCandidates => [.. _cycle.Select(c => c.Text)];

	public int SelectedSuggestionIndex { get; private set; } = -1;

	private string Prefix => Input.Substring(0, Cursor);

	public IReadOnlyList<CommandSuggestion> LiveSuggestions => IsOpen ? _completion.Suggest(Prefix) : [];

	// A recalled command must not steal the next history arrow. Tab or an edit resumes completion.
	public IReadOnlyList<CommandSuggestion> DisplaySuggestions => _historyIndex >= 0 || HasSelection
		? [] : _cycle.Count > 0 ? _cycle : LiveSuggestions;

	public ConsoleCompletionMenu ShowMenu(int capacity)
	{
		_menu.Show(DisplaySuggestions, SelectedSuggestionIndex, capacity);
		return _menu;
	}

	public CommandHint? Hint => IsOpen && !HasSelection && _historyIndex < 0 ? _completion.GetHint(Input, Cursor) : null;

	public void Open(bool plainChat = false)
	{
		if (IsOpen)
		{
			return;
		}

		IsOpen = true;
		SetInput(plainChat ? string.Empty : "/");
	}

	public void Close()
	{
		var wasOpen = IsOpen;
		IsOpen = false;
		SetInput("");
		_editHistory.Clear();
		if (wasOpen)
		{
			Closed?.Invoke();
		}
	}

	public void SetInput(string value, int? cursor = null)
	{
		_editor.SetInput(value, cursor);
		_historyIndex = -1;
		_draft = default;
		ResetCompletions();
	}

	public void SetCursor(int position) => Navigate(() => _editor.SetCursor(position));

	public int CursorAtX(float x, Func<int, float> measurePrefix) => _editor.CursorAtX(x, measurePrefix);

	public void SelectAll() => Navigate(_editor.SelectAll);

	public void SetSelection(int start, int end) => Navigate(() => _editor.SetSelection(start, end));

	public void MoveCursorLeft(bool extendSelection = false) => Navigate(() => _editor.MoveCursorLeft(extendSelection));

	public void MoveCursorRight(bool extendSelection = false) => Navigate(() => _editor.MoveCursorRight(extendSelection));

	public void MoveWordLeft(bool extendSelection = false) => Navigate(() => _editor.MoveWordLeft(extendSelection));

	public void MoveWordRight(bool extendSelection = false) => Navigate(() => _editor.MoveWordRight(extendSelection));

	public void MoveHome(bool extendSelection = false) => Navigate(() => _editor.MoveHome(extendSelection));

	public void MoveEnd(bool extendSelection = false) => Navigate(() => _editor.MoveEnd(extendSelection));

	private void Navigate(Action move)
	{
		if (IsOpen)
		{
			move();
			ResetCompletions();
		}
	}

	public void InsertChar(char c)
	{
		if (IsOpen && _editor.TryReadCharacter(c, out var text))
		{
			BeginEdit();
			_editor.InsertPreparedText(text);
		}
	}

	public void InsertText(string text)
	{
		if (!IsOpen || string.IsNullOrEmpty(text))
		{
			return;
		}

		// Paste stays a single editable line; clipboard line breaks never become extra submissions.
		var singleLine = _editor.PrepareInsertion(text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ')
			.Replace('\t', ' ').Replace('\u2028', ' ').Replace('\u2029', ' '));
		if (singleLine.Length == 0)
		{
			return;
		}

		BeginEdit();
		_editor.InsertPreparedText(singleLine);
	}

	public bool DeleteSelection() => DeleteIf(HasSelection, _editor.DeleteSelection);

	public bool Backspace() => DeleteIf(HasSelection || Cursor > 0, _editor.Backspace);

	public bool Delete() => DeleteIf(HasSelection || Cursor < Input.Length, _editor.Delete);

	public bool BackspaceWord() => DeleteIf(HasSelection || Cursor > 0, _editor.BackspaceWord);

	public bool DeleteWord() => DeleteIf(HasSelection || Cursor < Input.Length, _editor.DeleteWord);

	private bool DeleteIf(bool possible, Func<bool> delete)
	{
		if (!IsOpen || !possible)
		{
			return false;
		}

		BeginEdit();
		return delete();
	}

	private void BeginEdit()
	{
		CaptureEdit();
		ResetCompletions();
	}

	private void CaptureEdit()
	{
		_editHistory.Capture(Input, Cursor);
		_historyIndex = -1;
	}

	public bool Submit()
	{
		var text = Input.Trim();
		if (!IsOpen || text.Length == 0)
		{
			return false;
		}

		var line = text[0] == '/' ? Input.TrimStart() : text;
		if (!_control.TryExecute(line))
		{
			return false;
		}

		_history.Record(line);
		SetInput("");
		_editHistory.Clear();
		return true;
	}

	public bool SubmitOrClose()
	{
		if (!IsOpen || string.IsNullOrWhiteSpace(Input))
		{
			return Escape();
		}

		// A refused command has a reply. An unsent message still belongs to its author.
		var command = Input.TrimStart().StartsWith("/", StringComparison.Ordinal) && !PrivateChatCommands.IsPrivateInput(Input);
		if (!Submit() && !command)
		{
			return false;
		}

		Close();
		return true;
	}

	public bool Escape()
	{
		if (!IsOpen)
		{
			return false;
		}

		Close();
		return true;
	}

	public bool PreviousHistory() => WalkHistory(-1, false);

	public bool NextHistory() => WalkHistory(1, false);

	public bool PreviousCommand() => WalkHistory(-1, true);

	public bool NextCommand() => WalkHistory(1, true);

	private bool WalkHistory(int direction, bool commandsOnly)
	{
		if (!IsOpen || (_historyIndex < 0 && direction > 0))
		{
			return false;
		}

		var index = (_historyIndex < 0 ? History.Count : _historyIndex) + direction;
		while (commandsOnly && index >= 0 && index < History.Count && History[index][0] != '/')
		{
			index += direction;
		}

		if (index < 0)
		{
			return false;
		}

		if (index >= History.Count)
		{
			SetInput(_draft.Text, _draft.Cursor);
			return true;
		}

		if (_historyIndex < 0)
		{
			_draft = (Input, Cursor);
		}

		_historyIndex = index;
		_editor.SetInput(History[index]);
		ResetCompletions();
		return true;
	}

	public bool MoveSelection(int delta) => Choose(delta, preview: true);

	public bool CycleCompletion() => Choose(1, preview: false);

	public bool CycleCompletionBackwards() => Choose(-1, preview: false);

	private bool Choose(int delta, bool preview)
	{
		if (!IsOpen || HasSelection)
		{
			return false;
		}

		var pointed = _menu.Pointed;
		if (_cycle.Count == 0)
		{
			// The catalog can change between a repaint and a key press. Use the rows the player saw.
			var candidates = _menu.Rows.Count > 0 ? _menu.Rows : preview ? DisplaySuggestions : LiveSuggestions;
			if (candidates.Count == 0)
			{
				return false;
			}

			CaptureEdit();
			_cycleOrigin = (Input, Cursor);
			_cycle = candidates;
			SelectedSuggestionIndex = delta < 0 ? candidates.Count - 1 : 0;
		}
		else if (pointed < 0 && (preview || !_preview))
		{
			var count = _cycle.Count;
			SelectedSuggestionIndex = (SelectedSuggestionIndex + delta + count) % count;
			if (!preview && SelectedSuggestionIndex == _filterRow)
			{
				// Tab keeps cycling the original choices. An arrow or pointer can take the bracket.
				SelectedSuggestionIndex = (SelectedSuggestionIndex + delta + count) % count;
			}
		}

		if (pointed >= 0)
		{
			SelectedSuggestionIndex = preview || delta < 0 ? (pointed + delta + _cycle.Count) % _cycle.Count : pointed;
		}

		var chosen = _cycle[SelectedSuggestionIndex];
		ShowFilterOption(chosen);
		_menu.UseKeyboard(SelectedSuggestionIndex);
		Apply(_cycleOrigin, chosen);
		_preview = preview;
		if (!preview && chosen.ResetCycle)
		{
			ResetCompletions();
		}

		return true;
	}

	// Keep the optional continuation next to the current selector while cycling.
	// It edits from the same origin as the other rows, even in the middle of a line.
	private void ShowFilterOption(CommandSuggestion chosen)
	{
		if (chosen.Hint == CommandSuggestionHint.SelectorOpen)
		{
			return;
		}

		if (_filterRow >= 0)
		{
			_cycle = [.. _cycle.Where((_, i) => i != _filterRow)];
			if (SelectedSuggestionIndex > _filterRow)
			{
				SelectedSuggestionIndex--;
			}
			_filterRow = -1;
		}

		if (CommandSelectorSuggestions.IsBase(chosen) && !_cycle.Any(s => s.Hint == CommandSuggestionHint.SelectorOpen))
		{
			_filterRow = SelectedSuggestionIndex + 1;
			_cycle = [.. _cycle.Take(_filterRow), CommandSelectorSuggestions.Open(chosen.Text), .. _cycle.Skip(_filterRow)];
		}
	}

	public bool AcceptSuggestion(CommandSuggestion suggestion)
	{
		if (!IsOpen)
		{
			return false;
		}

		var origin = _cycle.Count > 0 ? _cycleOrigin : (Input, Cursor);
		if (_cycle.Count == 0)
		{
			BeginEdit();
		}

		Apply(origin, suggestion);
		ResetCompletions();
		return true;
	}

	private void Apply((string Text, int Cursor) origin, CommandSuggestion suggestion)
	{
		var edit = ConsoleCompletionEdit.For(origin.Text, origin.Cursor, suggestion);
		_editor.SetInput(edit.Text, edit.Cursor);
	}

	public string PreviewSuffix(CommandSuggestion suggestion)
	{
		if (HasSelection || Cursor != Input.Length || _cycle.Count > 0 || !IsOpen)
		{
			return "";
		}

		var edit = ConsoleCompletionEdit.For(Input, Cursor, suggestion);
		return edit.Text.StartsWith(Input, StringComparison.OrdinalIgnoreCase) ? edit.Text.Substring(Cursor) : "";
	}

	public bool Undo()
	{
		if (!IsOpen || !_editHistory.TryUndo(Input, Cursor, out var input, out var cursor))
		{
			return false;
		}

		SetInput(input, cursor);
		return true;
	}

	public bool Redo()
	{
		if (!IsOpen || !_editHistory.TryRedo(Input, Cursor, out var input, out var cursor))
		{
			return false;
		}

		SetInput(input, cursor);
		return true;
	}

	private void ResetCompletions()
	{
		_menu.Clear();
		_cycle = [];
		_filterRow = -1;
		_cycleOrigin = default;
		SelectedSuggestionIndex = -1;
		_preview = false;
	}
}
