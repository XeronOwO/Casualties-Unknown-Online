using HarmonyLib;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Keep the native placement available to checks that run after generation has released its state.</summary>
internal static class SpawnRecorder
{
	private static (int World, int Depth, int Body, float Y)? _placed;

	internal static void Install(Harmony harmony) => harmony.Patch(AccessTools.Method(typeof(Body), nameof(Body.PlaceBody)),
		postfix: new HarmonyMethod(typeof(SpawnRecorder), nameof(Record)));

	private static void Record(Body __instance)
	{
		var world = WorldGeneration.world;
		if (world != null && world.generatingWorld && PlayerCamera.main != null && PlayerCamera.main.body == __instance)
		{
			_placed = (world.GetInstanceID(), world.biomeDepth, __instance.GetInstanceID(), __instance.transform.position.y);
		}
	}

	internal static float? SpawnY(Body body)
	{
		var world = WorldGeneration.world;
		return _placed is { } placed && world != null && placed.World == world.GetInstanceID()
			&& placed.Depth == world.biomeDepth && placed.Body == body.GetInstanceID() ? placed.Y : null;
	}
}
