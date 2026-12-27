using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Steamworks;
using UnityEngine;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Applies a temporary display and audio profile and suppresses persistent game, console and achievement writes.</summary>
internal static class LaunchSettings
{
	private static int _width;
	private static int _height;

	internal static void Install(Harmony harmony, Action<string> log)
	{
		var args = Environment.GetCommandLineArgs();
		if (Array.IndexOf(args, "-cuo-acceptance") < 0)
		{
			return;
		}

		_width = ReadDimension(args, "-screen-width");
		_height = ReadDimension(args, "-screen-height");
		// Unity can initialize audio before the game's first Settings.ApplyAll.
		AudioListener.volume = 0;
		ApplyWindowedResolution();
		harmony.Patch(AccessTools.Method(typeof(Settings), nameof(Settings.SaveSettings)),
			prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(SkipSave)));
		harmony.Patch(AccessTools.Method(typeof(ConsoleScript), "WriteConsoleSettings"),
			prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(SkipSave)));
		harmony.Patch(AccessTools.Method(typeof(SteamManager), nameof(SteamManager.TryUnlockAchievement)),
			prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(SkipSave)));
		harmony.Patch(AccessTools.Method(typeof(Settings), nameof(Settings.DefaultSettings)),
			postfix: new HarmonyMethod(typeof(LaunchSettings), nameof(OverrideDefaults)));
		harmony.Patch(AccessTools.Method(typeof(Settings), nameof(Settings.ApplyAll)),
			prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(OverrideLoadedSettings)),
			postfix: new HarmonyMethod(typeof(LaunchSettings), nameof(ApplyWindowedResolution)));
		log($"[Acceptance] windowed launch profile installed at {_width}x{_height}, output volume={AudioListener.volume.ToString(CultureInfo.InvariantCulture)}, game settings, native console settings and achievement writes disabled.");

		// Keep the Online UI and the real Steam callbacks in the test, without listing a test room publicly.
		harmony.Patch(AccessTools.Method(typeof(SteamMatchmaking), nameof(SteamMatchmaking.CreateLobby)),
			prefix: new HarmonyMethod(typeof(LaunchSettings), nameof(RestrictLobby)));
		log("[Acceptance] Steam lobby creation limited to two players, friends only.");
	}

	private static void RestrictLobby(ref ELobbyType __0, ref int __1)
	{
		__0 = ELobbyType.k_ELobbyTypeFriendsOnly;
		__1 = 2;
	}

	private static int ReadDimension(string[] args, string name)
	{
		var index = Array.IndexOf(args, name);
		return index >= 0 && index + 1 < args.Length
			&& int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var pixels) ? pixels : 0;
	}

	private static bool SkipSave() => false;

	private static void OverrideDefaults(List<Setting> __result) => Apply(__result);

	private static void OverrideLoadedSettings(List<Setting>? ___settings)
	{
		if (___settings is not null)
		{
			Apply(___settings);
		}
	}

	private static void Apply(List<Setting> settings)
	{
		foreach (var setting in settings)
		{
			switch (setting.name)
			{
				case "fullscreen":
					setting.SetValue(false);
					break;
				case "mastervolume":
					setting.SetValue(0f);
					break;
				case "reswidth" when _width > 0:
					setting.SetValue(_width);
					break;
				case "resheight" when _height > 0:
					setting.SetValue(_height);
					break;
			}
		}
	}

	private static void ApplyWindowedResolution()
	{
		if (_width > 0 && _height > 0)
		{
			Screen.SetResolution(_width, _height, false);
		}
	}
}
