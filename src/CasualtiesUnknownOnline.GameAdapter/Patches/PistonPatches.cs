using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The moving piston is on the same layer as static ground. A guest keeps its
/// native body contact and movement, while loose items follow the host's stroke.
/// </summary>
[HarmonyPatch(typeof(PistonScript), "Update")]
internal static class PistonPatches
{
	private const int ItemLayerMask = 1 << ItemPositionFollow.ItemLayer;
	// Track whether this patch supplied the bit so teardown preserves prefab and mod exclusions.
	private static readonly Dictionary<Rigidbody2D, bool> GuestPistons = [];

	private static void Prefix(Rigidbody2D ___piston)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: false } || ___piston == null
			|| GuestPistons.ContainsKey(___piston))
		{
			return;
		}

		var mask = (int)___piston.excludeLayers;
		var added = (mask & ItemLayerMask) == 0;
		if (added)
		{
			___piston.excludeLayers = mask | ItemLayerMask;
		}

		GuestPistons.Add(___piston, added);
	}

	internal static void Reset()
	{
		foreach (var entry in GuestPistons)
		{
			if (entry.Value && entry.Key != null)
			{
				entry.Key.excludeLayers = (int)entry.Key.excludeLayers & ~ItemLayerMask;
			}
		}

		GuestPistons.Clear();
	}
}
