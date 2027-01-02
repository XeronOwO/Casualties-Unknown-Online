using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// A virtual source keeps advancing even when Unity cannot mix it.
/// Reserve priority only for the game's music, leaving its volume,
/// local mute, cutscene rules, fades and choice of track intact.
/// </summary>
internal static class EncounterMusicPatches
{
	private const int MusicPriority = 32;

	internal static void Prioritize(AudioSource source)
	{
		source.priority = Math.Min(source.priority, MusicPriority);
	}

	[HarmonyPatch(typeof(MusicManager), "Start")]
	internal static class Tracks
	{
		private static void Postfix(AudioSource ___source, List<AudioSource> ___droneSources)
		{
			Prioritize(___source);
			foreach (var track in ___droneSources)
			{
				Prioritize(track);
			}
		}
	}

	// These two coroutines create their sources after Start. Each has
	// one playback loop. Reserve the voices before the fade from zero.
	[HarmonyPatch(typeof(MusicManager), nameof(MusicManager.AscentMusic), MethodType.Enumerator)]
	internal static class Ascent
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			PrioritizeLoop(instructions);
	}

	[HarmonyPatch(typeof(MusicManager), nameof(MusicManager.EscapeMusic), MethodType.Enumerator)]
	internal static class Escape
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
			PrioritizeLoop(instructions);
	}

	private static IEnumerable<CodeInstruction> PrioritizeLoop(IEnumerable<CodeInstruction> instructions)
	{
		var play = AccessTools.Method(typeof(AudioSource), nameof(AudioSource.Play), Type.EmptyTypes);
		var code = instructions.ToList();
		if (code.Count(op => op.Calls(play)) != 1)
		{
			throw new InvalidOperationException("Expected a single playback loop for the layer tracks.");
		}
		return code.MethodReplacer(play, AccessTools.Method(typeof(EncounterMusicPatches), nameof(PlayLayer)));
	}

	private static void PlayLayer(AudioSource source)
	{
		Prioritize(source);
		source.Play();
	}
}
