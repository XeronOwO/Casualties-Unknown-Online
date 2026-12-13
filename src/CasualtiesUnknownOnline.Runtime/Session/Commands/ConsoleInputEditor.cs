using System;
using System.Globalization;
using System.Text;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// One input line. The editor moves in text elements; completion, history and
/// the renderer see UTF-16 offsets into the unchanged command string.
/// </summary>
public sealed class ConsoleInputEditor
{
	private int[] _starts = [];
	private int _caret;
	private int _anchor = -1;
	private char _pendingHigh;

	public string Input { get; private set; } = "";

	public int Cursor => Offset(_caret);

	public int SelectionStart => _anchor < 0 ? -1 : Offset(Math.Min(_anchor, _caret));

	public int SelectionEnd => _anchor < 0 ? -1 : Offset(Math.Max(_anchor, _caret));

	public bool HasSelection => _anchor >= 0 && _anchor != _caret;

	public string SelectedText => HasSelection ? Input.Substring(SelectionStart, SelectionEnd - SelectionStart) : "";

	public void SetInput(string value, int? cursor = null)
	{
		var position = cursor ?? int.MaxValue;
		SetLine(Clean(value ?? "", ref position));
		SetCursor(position);
	}

	public void RestoreState(string input, int cursor) => SetInput(input, cursor);

	public void SetCursor(int position) => MoveTo(ElementAt(position), false);

	public void SelectAll() => SetSelection(0, Input.Length);

	public void SetSelection(int start, int end)
	{
		_pendingHigh = '\0';
		// A partial range includes the entire touched element, in either direction.
		_anchor = ElementAt(start, roundUp: start > end);
		_caret = ElementAt(end, roundUp: end > start);
	}

	internal int CursorAtX(float x, Func<int, float> measurePrefix)
	{
		var low = 0;
		var high = _starts.Length;
		while (low < high)
		{
			var mid = low + (high - low) / 2;
			if (x < (measurePrefix(Offset(mid)) + measurePrefix(Offset(mid + 1))) * 0.5f)
			{
				high = mid;
			}
			else
			{
				low = mid + 1;
			}
		}

		return Offset(low);
	}

	public void InsertChar(char c)
	{
		if (TryReadCharacter(c, out var text))
		{
			InsertPreparedText(text);
		}
	}

	// Unity can deliver one supplementary character as two KeyDown events.
	// Do not change the selection, history or suggestions until it is complete.
	internal bool TryReadCharacter(char c, out string text)
	{
		text = "";
		if (c == '\0')
		{
			return false;
		}

		var high = _pendingHigh;
		_pendingHigh = '\0';
		if (char.IsHighSurrogate(c))
		{
			_pendingHigh = c;
			return false;
		}

		if (char.IsLowSurrogate(c))
		{
			if (high == '\0')
			{
				return false;
			}

			text = char.ConvertFromUtf32(char.ConvertToUtf32(high, c));
			return true;
		}

		if (IsControl(c))
		{
			return false;
		}

		text = c.ToString();
		return true;
	}

	public void InsertText(string text) => InsertPreparedText(PrepareInsertion(text));

	internal string PrepareInsertion(string text)
	{
		_pendingHigh = '\0';
		var position = 0;
		return Clean(text ?? "", ref position);
	}

	internal void InsertPreparedText(string text)
	{
		if (text.Length > 0)
		{
			Replace(HasSelection ? SelectionStart : Cursor, HasSelection ? SelectionEnd : Cursor, text);
		}
	}

	public bool DeleteSelection() => HasSelection && Replace(SelectionStart, SelectionEnd, "");

	public bool Backspace() => DeleteSelection() || (_caret > 0 && Replace(Offset(_caret - 1), Cursor, ""));

	public bool Delete() => DeleteSelection() || (_caret < _starts.Length && Replace(Cursor, Offset(_caret + 1), ""));

	public bool BackspaceWord() => DeleteSelection() || (_caret > 0 && Replace(Offset(WordLeft()), Cursor, ""));

	public bool DeleteWord() => DeleteSelection() || (_caret < _starts.Length && Replace(Cursor, Offset(WordRight()), ""));

	public void MoveCursorLeft(bool extendSelection = false) =>
		MoveTo(HasSelection && !extendSelection ? Math.Min(_anchor, _caret) : Math.Max(0, _caret - 1), extendSelection);

	public void MoveCursorRight(bool extendSelection = false) =>
		MoveTo(HasSelection && !extendSelection ? Math.Max(_anchor, _caret) : Math.Min(_starts.Length, _caret + 1), extendSelection);

	public void MoveWordLeft(bool extendSelection = false) => MoveTo(WordLeft(), extendSelection);

	public void MoveWordRight(bool extendSelection = false) => MoveTo(WordRight(), extendSelection);

	public void MoveHome(bool extendSelection = false) => MoveTo(0, extendSelection);

	public void MoveEnd(bool extendSelection = false) => MoveTo(_starts.Length, extendSelection);

	private void MoveTo(int index, bool extendSelection)
	{
		_pendingHigh = '\0';
		_anchor = extendSelection ? (_anchor < 0 ? _caret : _anchor) : -1;
		_caret = index;
	}

	private int WordLeft()
	{
		var i = _caret;
		while (i > 0 && char.IsWhiteSpace(Input[_starts[i - 1]]))
		{
			i--;
		}

		while (i > 0 && !char.IsWhiteSpace(Input[_starts[i - 1]]))
		{
			i--;
		}

		return i;
	}

	private int WordRight()
	{
		var i = _caret;
		while (i < _starts.Length && char.IsWhiteSpace(Input[_starts[i]]))
		{
			i++;
		}

		while (i < _starts.Length && !char.IsWhiteSpace(Input[_starts[i]]))
		{
			i++;
		}

		return i;
	}

	private bool Replace(int start, int end, string text)
	{
		SetLine(Input.Substring(0, start) + text + Input.Substring(end));
		// A suffix can combine with the inserted text, e.g. typing before a leading accent.
		MoveTo(ElementAt(start + text.Length, roundUp: true), false);
		return true;
	}

	private void SetLine(string text)
	{
		Input = text;
		_starts = StringInfo.ParseCombiningCharacters(text);
	}

	private int Offset(int index) => index == _starts.Length ? Input.Length : _starts[index];

	private int ElementAt(int offset, bool roundUp = false)
	{
		if (offset <= 0 || offset >= Input.Length)
		{
			return offset <= 0 ? 0 : _starts.Length;
		}

		var index = Array.BinarySearch(_starts, offset);
		return index >= 0 ? index : ~index - (roundUp ? 0 : 1);
	}

	private static bool IsControl(char c) => char.IsControl(c) || c is '\u2028' or '\u2029';

	private static string Clean(string text, ref int cursor)
	{
		StringBuilder? clean = null;
		var start = 0;
		var originalCursor = cursor;
		for (var i = 0; i < text.Length; i++)
		{
			if (char.IsSurrogatePair(text, i))
			{
				i++;
				continue;
			}

			if (!IsControl(text[i]) && !char.IsSurrogate(text[i]))
			{
				continue;
			}

			clean ??= new StringBuilder(text.Length);
			clean.Append(text, start, i - start);
			start = i + 1;
			if (i < originalCursor)
			{
				cursor--;
			}
		}

		return clean is null ? text : clean.Append(text, start, text.Length - start).ToString();
	}
}
