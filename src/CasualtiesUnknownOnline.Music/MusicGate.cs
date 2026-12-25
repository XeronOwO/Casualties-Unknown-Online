using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using UnityEngine;

namespace CasualtiesUnknownOnline.Music;

/// <summary>The bound mod owns the same selector and session throughout its lifetime.</summary>
internal static class MusicGate
{
	internal static MusicMod? Mod { get; set; }
	internal static ILogger? Log => Mod?.Context.Logger;
	internal static string Text(string key, params object[] values) =>
		Mod?.Context.Localisation.Format("cuo.music." + key, values) ?? key;

	private static readonly FieldInfo LoadingField = AccessTools.Field(typeof(MP3Menu), "loadingMusic");
	internal static bool Loading => LoadingField.GetValue(null) is true;

	private static string? _folder;
	private static int _first;
	private static Task<byte[]>? _read;
	private static AudioClip? _choice;
	private static string _format = "";
	internal static bool Reading => _read != null;

	internal static void Catalogue(string folder)
	{
		_folder = folder;
		_first = MP3Menu.clips.Count;
	}

	internal static string? Selection(MP3Menu menu)
	{
		var index = menu.dropdown.value;
		if (_folder == null || MusicGate.Loading || index < _first || MP3Menu.clips == null
			|| index >= MP3Menu.clips.Count || index >= MP3Menu.dropdownList.Count || MP3Menu.clips[index] == null)
		{
			return null;
		}

		var name = MP3Menu.dropdownList[index].text;
		if (index >= menu.dropdown.options.Count || name != menu.dropdown.options[index].text)
		{
			return null;
		}
		return string.IsNullOrEmpty(name) || name != Path.GetFileName(name) || !MusicWire.Supported(Path.GetExtension(name).ToLowerInvariant())
			? null : Path.Combine(_folder, name);
	}

	internal static void Share(MP3Menu menu)
	{
		if (Reading || MusicGate.Loading || Selection(menu) is not { } path || Mod?.Room == null)
		{
			return;
		}

		_choice = MP3Menu.clips[menu.dropdown.value];
		_format = Path.GetExtension(path).ToLowerInvariant();
		_read = ReadAsync(path);
	}

	private static async Task<byte[]> ReadAsync(string path)
	{
		try
		{
			if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
			{
				return [];
			}
			using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
			if (file.Length is <= 0 or > MusicWire.MaximumBytes)
			{
				return [];
			}

			var bytes = new byte[(int)file.Length];
			for (var read = 0; read < bytes.Length;)
			{
				var amount = await file.ReadAsync(bytes, read, bytes.Length - read).ConfigureAwait(false);
				if (amount == 0)
				{
					return [];
				}
				read += amount;
			}
			return bytes;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
		{
			return [];
		}
	}

	internal static void Tick(MusicShareService room, MusicDevice player)
	{
		if (_read is not { IsCompleted: true } pending)
		{
			return;
		}

		_read = null;
		if (pending.Status != TaskStatus.RanToCompletion || pending.Result.Length == 0 || _choice == null)
		{
			_choice = null;
			player.Notice("unreadable");
			return;
		}

		player.Select(_choice);
		_choice = null;
		if (!room.Share(_format, pending.Result))
		{
			player.Select(null);
			player.Notice("failed");
		}
	}

	internal static void Reset()
	{
		_read = null;
		_choice = null;
	}
}
