using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>One bounded, replace-on-write file beside the local BepInEx preferences.</summary>
public sealed class ConsoleHistoryFile(string path, ILogger<ConsoleHistoryFile> log)
{
	internal IReadOnlyList<string> Load()
	{
		try
		{
			if (!File.Exists(path) || new FileInfo(path).Length > 2 * 1024 * 1024)
			{
				return [];
			}

			return File.ReadAllLines(path, Encoding.UTF8);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			log.LogWarning(ex, "Could not load local command history.");
			return [];
		}
	}

	internal bool Save(IReadOnlyList<string> lines)
	{
		var temporary = path + ".tmp";
		try
		{
			File.WriteAllLines(temporary, lines, Encoding.UTF8);
			if (File.Exists(path))
			{
				File.Replace(temporary, path, destinationBackupFileName: null);
			}
			else
			{
				File.Move(temporary, path);
			}

			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			log.LogWarning(ex, "Could not save local command history.");
			return false;
		}
	}
}
