using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>The visible slice of the current candidates. Moving the pointer never edits the draft.</summary>
public sealed class ConsoleCompletionMenu
{
	internal int Pointed { get; private set; } = -1;

	public IReadOnlyList<CommandSuggestion> Rows { get; private set; } = [];

	public int First { get; private set; }

	public int Visible { get; private set; }

	public int Active { get; private set; } = -1;

	internal void Show(IReadOnlyList<CommandSuggestion> rows, int selected, int capacity)
	{
		Rows = rows;
		Visible = Math.Min(rows.Count, Math.Max(1, capacity));
		First = Math.Min(First, rows.Count - Visible);
		if (Pointed < First || Pointed >= First + Visible)
		{
			Pointed = -1;
		}

		if (Pointed == -1 && selected >= 0)
		{
			First = Math.Min(selected, Math.Max(First, selected - Visible + 1));
		}

		Active = Visible == 0 ? -1 : Pointed >= 0 ? Pointed : Math.Max(First, selected);
	}

	public void Point(int visibleRow, int scrollRows = 0)
	{
		if (visibleRow >= 0 && visibleRow < Visible)
		{
			First = Math.Max(0, Math.Min(Rows.Count - Visible, First + scrollRows));
			Active = Pointed = First + visibleRow;
		}
	}

	internal void UseKeyboard(int selected)
	{
		Pointed = -1;
		if (Rows.Count > 0)
		{
			Show(Rows, selected, Visible);
		}
	}

	internal void Clear() => Show([], -1, 0);
}
