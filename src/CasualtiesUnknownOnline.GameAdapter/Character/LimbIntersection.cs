using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Read disabled clone colliders in their rendered pose without waking the ragdoll.</summary>
internal static class LimbIntersection
{
	internal static StrikeIntersection Trace(PlayerStrike strike, Collider2D shape)
	{
		var trace = new StrikeIntersection(strike);
		var pose = shape.transform;
		var center = Project(pose.TransformPoint(shape.offset));
		var x = Project(pose.TransformVector(Vector3.right));
		var y = Project(pose.TransformVector(Vector3.up));
		switch (shape)
		{
			case BoxCollider2D box:
				trace.Box(center, x * (box.size.x * 0.5f), y * (box.size.y * 0.5f));
				break;
			case CircleCollider2D circle:
				trace.Circle(center, circle.radius * Mathf.Max(x.Length(), y.Length()));
				break;
			case CapsuleCollider2D capsule:
				var vertical = capsule.direction == CapsuleDirection2D.Vertical;
				var half = (vertical ? capsule.size.y : capsule.size.x) * 0.5f;
				var radius = (vertical ? capsule.size.x : capsule.size.y) * 0.5f;
				var axis = (vertical ? y : x) * Mathf.Max(0f, half - radius);
				var side = (vertical ? x : y) * radius;
				trace.Box(center, axis, side);
				trace.Circle(center + axis, side.Length());
				trace.Circle(center - axis, side.Length());
				break;
			case PolygonCollider2D polygon:
				for (var i = 0; i < polygon.pathCount; i++)
				{
					var path = polygon.GetPath(i);
					for (var j = 0; j < path.Length; j++)
					{
						trace.Edge(Project(pose.TransformPoint(shape.offset + path[j])),
							Project(pose.TransformPoint(shape.offset + path[(j + 1) % path.Length])));
					}
				}
				break;
		}
		return trace;
	}

	private static Point Project(Vector3 value) => new(value.x, value.y);
}
