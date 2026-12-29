using System;
using System.Collections.Generic;
using HarmonyLib;

namespace CasualtiesCraft;

/// <summary>Add each translated note once, even if the language was already loaded at startup.</summary>
[HarmonyPatch(typeof(Locale), nameof(Locale.LoadLanguage))]
internal static class StoryNotes
{
	private static readonly List<(List<(string, string, string)> Pool, (string, string, string) Note)> Added = [];

	internal static void Clear()
	{
		foreach (var (pool, note) in Added)
		{
			pool.Remove(note);
		}
		Added.Clear();
	}

	[HarmonyPostfix]
	internal static void Load()
	{
		Clear();
		if (GameBindings.Active is not { } mod || Locale.currentLang?.notes is not { } notes)
		{
			return;
		}
		Append(notes, id => mod.Translate("other", id));
	}

	internal static void Append(List<(string, string, string)>[] notes, Func<string, string> text)
	{
		for (var i = 1; i < notes.Length && i <= 5; i++)
		{
			var entry = (text(i == 5 ? "traveller_note" : "lime_note_layer" + i), "", i == 5 ? "experiment" : "milky");
			if (notes[i] is { } pool && !pool.Contains(entry))
			{
				pool.Add(entry);
				Added.Add((pool, entry));
			}
		}
	}
}
