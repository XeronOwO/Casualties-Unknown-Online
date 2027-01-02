using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using MusicShare.Core;

namespace MusicShare;

internal static class MusicGate
{
	internal static MusicMod? Mod { get; set; }
	private static readonly FieldInfo LoadingField = AccessTools.Field(typeof(MP3Menu), "loadingMusic");
	internal static bool Loading => LoadingField.GetValue(null) is true;
	private static int _installed;

	// Native catalogue entries have synthetic extensions. Never classify them by their display name.
	internal static void Catalogue() => _installed = MP3Menu.clips.Count;

	internal static bool Select(MP3Menu menu, ulong device, MusicRoom room)
	{
		var index = menu.dropdown.value;
		if (device == 0 || Mod == null || index < 0 || index >= MP3Menu.clips.Count
			|| index >= menu.dropdown.options.Count || MP3Menu.clips[index] is not { } clip || clip == null)
		{
			Failure("unavailable");
			return false;
		}

		try
		{
			var output = new MusicDevice(Mod, device);
			var track = output.Select(clip, index < _installed);
			if (room.Play(device, output, track))
			{
				return true;
			}
			Failure("unavailable");
		}
		catch (Exception exception)
		{
			Mod.Context.Logger.LogWarning("[Music] Cannot open the MP3 selection ({Reason}).", exception.GetType().Name);
			Failure("unreadable");
		}
		return false;
	}

	internal static void Failure(string key)
	{
		if (PlayerCamera.main != null && Mod != null)
		{
			PlayerCamera.main.DoAlert(Mod.Context.Localisation.Format("cuo.music." + key));
		}
	}
}
