using System;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Follow immediately without the local pointer offset. Use the same visible
/// rectangle as the native camera so a target at the ceiling cannot expose
/// the inactive radiation line parked above the layer.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleCameraPosition")]
internal static class PlayerCameraHandleCameraPositionPatch
{
	private static bool Prefix(PlayerCamera __instance)
	{
		var target = SpectatorCameraService.WatchTarget;
		if (target == null)
		{
			return true;
		}

		var layer = WorldGeneration.world;
		var lens = Camera.main;
		if (layer == null || lens == null || !layer.worldExists || layer.generatingWorld)
		{
			return true;
		}

		var position = target.position;
		var (x, y) = FollowCenter(position.x, position.y, layer.width, layer.height, lens.orthographicSize, lens.aspect);
		__instance.transform.SetPositionAndRotation(new Vector3(x, y, -3f), Quaternion.identity);
		return false;
	}

	private static (float X, float Y) FollowCenter(float x, float y, float width, float height, float size, float aspect)
	{
		var limitX = Math.Max(0f, width * 0.5f - size * aspect);
		var limitY = Math.Max(0f, height * 0.5f - size);
		return (Math.Clamp(x, -limitX, limitX), Math.Clamp(y, -limitY, limitY));
	}
}
