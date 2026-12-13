using System;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Trap placement uses native spawn height, not the body's physics pose after a yield.</summary>
internal static class GeneratedTrapHeight
{
	private static bool _generating;
	private static bool _replaying;
	private static WeakReference<Body>? _placedBody;
	private static float _height;

	internal static void Begin()
	{
		_placedBody = null;
		_generating = true;
	}

	internal static void NotePlacedBody(Body body, float height)
	{
		if (_generating && _placedBody is null)
		{
			_placedBody = new WeakReference<Body>(body);
			_height = height;
		}
	}

	internal static float? SpawnY(Body body) =>
		_placedBody is not null && _placedBody.TryGetTarget(out var placed) && ReferenceEquals(placed, body) ? _height : null;

	internal static float Read(Body body) =>
		(_generating || _replaying ? SpawnY(body) : null) ?? body.transform.position.y;

	internal static void ReplayModifier(LayerModifier modifier, WorldGeneration world)
	{
		try
		{
			_replaying = true;
			modifier.Initialize(world);
		}
		finally
		{
			_replaying = false;
		}
	}

	internal static void End(bool completed)
	{
		_generating = false;
		// Guest modifiers can run after the coroutine returns, including after a position restore.
		if (!completed)
		{
			_placedBody = null;
		}
	}
}
