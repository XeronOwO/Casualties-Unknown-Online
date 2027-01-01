using System.Collections.Generic;
using UnityEngine;

namespace SkinSyncMod;

internal static class SkinAppearance
{
	private static readonly Dictionary<GameObject, SkinSyncSettings> Looks = [];
	internal static GameObject? Local { get; set; }
	internal static bool HideOwnGear { get; set; }
	internal static bool HideWearables(GameObject body) => body == Local && HideOwnGear && Looks.ContainsKey(body);
	internal static void Set(GameObject body, SkinSyncSettings settings) => Looks[body] = settings;
	internal static SkinSyncSettings? For(GameObject body) =>
		body != null && Looks.TryGetValue(body, out var settings) ? settings : null;
	internal static void Prune()
	{
		List<GameObject>? dead = null;
		foreach (var go in Looks.Keys)
		{
			if (go == null)
			{
				(dead ??= new()).Add(go!);
			}
		}
		if (dead != null)
		{
			foreach (var go in dead)
			{
				Looks.Remove(go);
			}
		}
	}

	internal static void Remove(GameObject body) => Looks.Remove(body);
}
