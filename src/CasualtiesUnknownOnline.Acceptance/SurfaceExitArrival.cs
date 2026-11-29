using HarmonyLib;
using UnityEngine;
using UnityTime = UnityEngine.Time;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Places the local body at the surface exit on the native frame that evaluates the threshold.</summary>
internal static class SurfaceExitArrival
{
	private static Harmony? _harmony;
	private static WorldGeneration? _world;
	private static Body? _body;
	internal static int AppliedFrame { get; private set; } = -1;

	internal static void Stage(WorldGeneration world, Body body)
	{
		if (_harmony is null)
		{
			var harmony = new Harmony("CasualtiesUnknownOnline.Acceptance.SurfaceExitArrival");
			harmony.Patch(AccessTools.Method(typeof(WorldGeneration), "Update"),
				prefix: new HarmonyMethod(typeof(SurfaceExitArrival), nameof(Apply)));
			_harmony = harmony;
		}

		_world = world;
		_body = body;
		AppliedFrame = -1;
	}

	private static void Apply(WorldGeneration __instance)
	{
		if (_world != __instance) // Unity object — ==
		{
			return;
		}

		var body = _body;
		_world = null;
		_body = null;
		if (body == null || PlayerCamera.main == null || PlayerCamera.main.body != body || __instance.biomeDepth != 10)
		{
			return;
		}

		var target = body.transform.position;
		target.y = __instance.halfHeight + 8f;
		body.transform.position = target;
		AppliedFrame = UnityTime.frameCount;
	}
}
