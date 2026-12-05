namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Trap placement uses native spawn height, not the body's physics pose after a yield.</summary>
internal static class GeneratedTrapHeight
{
	private static bool _active;
	private static Body? _placedBody;
	private static float _height;

	internal static void Begin(bool active)
	{
		End();
		_active = active;
	}

	internal static void NotePlacedBody(Body body)
	{
		if (_active)
		{
			_placedBody = body;
			_height = body.transform.position.y;
		}
	}

	internal static float Read(Body body) =>
		ReferenceEquals(_placedBody, body) && _placedBody != null ? _height : body.transform.position.y;

	internal static void End()
	{
		_active = false;
		_placedBody = null;
	}
}
