using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Apply the native skip on each machine before that machine starts generating terrain.</summary>
internal static class DirectedLayerChange
{
	// RegenerateWorld's prefix runs synchronously while the iterator is being created.
	internal static int? Target { get; private set; }

	internal static void Follow(WorldGeneration world, int? target, bool twice, ILogger log)
	{
		if (target is not int layer)
		{
			world.StartCoroutine(world.RegenerateWorld(twice));
		}
		else if (!Start(world, layer))
		{
			log.LogWarning("[LayerDescent] cannot generate the host's layer {Target}; waiting for its baseline.", layer);
		}
	}

	internal static bool Start(WorldGeneration world, int layer)
	{
		if (layer < 0 || layer >= world.amountOfLayers || layer > byte.MaxValue || Target.HasValue)
		{
			return false;
		}

		var previous = HarmonyTraverse.ReadBiomeDepth();
		Target = layer;
		try
		{
			HarmonyTraverse.WriteBiomeDepth(layer - 1);
			world.StartCoroutine(world.RegenerateWorld(false));
			return true;
		}
		catch
		{
			HarmonyTraverse.WriteBiomeDepth(previous);
			throw;
		}
		finally
		{
			Target = null;
		}
	}
}
