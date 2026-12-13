namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Trap placement uses native spawn height, not the body's physics pose after a yield.</summary>
internal static class GeneratedTrapHeight
{
	private static bool _generating;
	private static Body? _placedBody;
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
			_placedBody = body;
			_height = height;
		}
	}

	internal static float? SpawnY(Body body) =>
		_generating && ReferenceEquals(_placedBody, body) ? _height : null;

	internal static float Read(Body body) =>
		SpawnY(body) ?? body.transform.position.y;

	internal static void End()
	{
		_generating = false;
		_placedBody = null;
	}
}
