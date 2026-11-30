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
	private static readonly AccessTools.FieldRef<PistonScript, Rigidbody2D> MovingBody =
		AccessTools.FieldRefAccess<PistonScript, Rigidbody2D>("piston");
	// Track whether this patch supplied the bit so teardown preserves prefab and mod exclusions.
	private static readonly Dictionary<Rigidbody2D, bool> GuestPistons = [];

	private static void Prefix(PistonScript __instance)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: false })
		{
			return;
		}

		var piston = MovingBody(__instance);
		if (piston == null || GuestPistons.ContainsKey(piston))
		{
			return;
		}

		var mask = (int)piston.excludeLayers;
		var added = (mask & ItemLayerMask) == 0;
		if (added)
		{
			piston.excludeLayers = mask | ItemLayerMask;
		}

		GuestPistons.Add(piston, added);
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
