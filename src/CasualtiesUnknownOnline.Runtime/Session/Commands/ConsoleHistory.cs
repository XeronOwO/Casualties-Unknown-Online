using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Local input recall. Chat and mod arguments never enter the restart history.</summary>
public sealed class ConsoleHistory
{
	internal const int Capacity = 64;
	internal const string ClearWord = "clear";
	private readonly ConsoleHistoryFile? _file;
	private readonly List<string> _entries = [];
	private readonly List<string> _saved = [];

	public ConsoleHistory(ConsoleHistoryFile? file = null)
	{
		_file = file;
		if (file is not null)
		{
			foreach (var line in file.Load().Where(CanSave))
			{
				Append(_saved, line);
			}

			_entries.AddRange(_saved);
		}
	}

	internal IReadOnlyList<string> Entries => _entries;

	internal void Record(string line)
	{
		if (line.Length == 0 || string.Equals(Verb(line), "/history", StringComparison.OrdinalIgnoreCase)
			|| PrivateChatCommands.IsPrivateInput(line))
		{
			return;
		}

		Append(_entries, line);
		if (_file is not null && CanSave(line) && Append(_saved, line))
		{
			_file.Save(_saved);
		}
	}

	internal bool Clear()
	{
		_entries.Clear();
		_saved.Clear();
		return _file?.Save(_saved) ?? true;
	}

	private static bool Append(List<string> list, string line)
	{
		if (list.Count > 0 && list[list.Count - 1] == line)
		{
			return false;
		}

		list.Add(line);
		if (list.Count > Capacity)
		{
			list.RemoveAt(0);
		}

		return true;
	}

	private static string Verb(string line)
	{
		var space = line.IndexOf(' ');
		return space < 0 ? line : line.Substring(0, space);
	}

	// New commands are memory-only until their arguments have been reviewed for private content.
	private static bool CanSave(string line) => line.Length is > 1 and <= 8192 && line[0] == '/' && !line.Any(char.IsControl)
		&& Verb(line).ToLowerInvariant() is "/help" or "/?" or "/players" or "/list" or "/rtt" or "/whoami"
			or "/gamemode" or "/heal" or "/kill" or "/deaths" or "/gamerule" or "/data" or "/give" or "/spectate" or "/summon";
}
