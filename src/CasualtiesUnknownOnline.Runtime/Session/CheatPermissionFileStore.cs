using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>Atomic host-local storage for the permanent Steam-ID cheat whitelist.</summary>
public sealed class CheatPermissionFileStore(string? filePath, ILogger<CheatPermissionFileStore> log)
{
	private readonly string? _filePath = filePath;
	private readonly ILogger<CheatPermissionFileStore> _log = log;

	internal bool TryLoad(out HashSet<ulong> ids)
	{
		ids = [];
		if (string.IsNullOrWhiteSpace(_filePath) || !File.Exists(_filePath))
		{
			return true;
		}

		try
		{
			using var stream = File.OpenRead(_filePath);
			var file = Serializer.Deserialize<CheatPermissionFile>(stream);
			if (file is null || file.Version != CheatPermissionFile.CurrentVersion)
			{
				_log.LogWarning("Cheat whitelist {Path} has no readable current-version payload — treated as empty.", _filePath);
				return false;
			}

			foreach (var steamId in file.WhitelistedSteamIds)
			{
				if (steamId != 0)
				{
					ids.Add(steamId);
				}
			}

			_log.LogInformation("Loaded {Count} whitelisted SteamID(s) from {Path}.", ids.Count, _filePath);
			return true;
		}
		catch (Exception ex)
		{
			_log.LogWarning(ex, "Cheat whitelist {Path} is corrupt or unreadable — treated as empty.", _filePath);
			ids = [];
			return false;
		}
	}

	internal bool Save(IEnumerable<ulong> ids)
	{
		if (string.IsNullOrWhiteSpace(_filePath))
		{
			return true;
		}

		var path = _filePath!;
		var directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		var tempPath = path + ".tmp";
		try
		{
			using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				Serializer.Serialize(stream, new CheatPermissionFile { WhitelistedSteamIds = [.. ids] });
				stream.Flush(true);
			}

			if (File.Exists(path))
			{
				File.Replace(tempPath, path, destinationBackupFileName: null);
			}
			else
			{
				File.Move(tempPath, path);
			}

			return true;
		}
		catch (Exception ex)
		{
			_log.LogWarning(ex, "Failed to write cheat whitelist {Path}.", path);
			try
			{
				if (File.Exists(tempPath))
				{
					File.Delete(tempPath);
				}
			}
			catch (Exception cleanup)
			{
				_log.LogWarning(cleanup, "Failed to remove abandoned cheat whitelist temp file {Path}.", tempPath);
			}

			return false;
		}
	}
}
