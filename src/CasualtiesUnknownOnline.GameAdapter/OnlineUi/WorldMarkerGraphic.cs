using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>One pooled, non-interactive mesh per marker. No dependency on TMP symbol coverage.</summary>
internal sealed class WorldMarkerGraphic : MaskableGraphic
{
	private const int Segments = 44;
	private static readonly Vector2[] UnitCircle = BuildCircle();
	private Vector2 _direction;
	private bool _ping;
	private bool _urgent;
	private float _pulse;

	internal static WorldMarkerGraphic Create(Transform parent)
	{
		var root = new GameObject("Marker Shape", typeof(RectTransform), typeof(CanvasRenderer))
		{
			layer = parent.gameObject.layer
		};
		root.transform.SetParent(parent, false);
		var shape = root.AddComponent<WorldMarkerGraphic>();
		shape.raycastTarget = false;
		shape.rectTransform.sizeDelta = new Vector2(96f, 96f);
		return shape;
	}

	internal void Show(in OnlineUiWorldMarker marker, Color tint, Vector2 centre, Rect bounds, Vector2 direction)
	{
		rectTransform.localPosition = new Vector3(bounds.xMin + centre.x, bounds.yMax - centre.y, 0f);
		if (!gameObject.activeSelf)
		{
			gameObject.SetActive(true);
		}

		color = tint;
		var ping = marker.Kind == OnlineUiWorldMarkerKind.LocationPing;
		if (_direction == direction && _ping == ping && _urgent == marker.Urgent && _pulse.Equals(marker.Pulse))
		{
			return;
		}

		_direction = direction;
		_ping = ping;
		_urgent = marker.Urgent;
		_pulse = marker.Pulse;
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper mesh)
	{
		mesh.Clear();
		var ink = new Color(0.025f, 0.035f, 0.045f, color.a * 0.9f);
		var bright = Color.Lerp(color, Color.white, 0.24f);
		bright.a = color.a;
		var white = new Color(1f, 1f, 1f, color.a);
		if (!_ping)
		{
			Arrow(mesh, _direction, Vector2.zero, ink, bright);
			return;
		}

		var urgentColor = new Color(1f, 0.34f, 0.15f, color.a);
		var accent = _urgent ? urgentColor : bright;
		var fade = 1f - _pulse;
		var radius = 16f + (14f * (1f - (fade * fade)));
		Ring(mesh, radius, 2.5f, new Color(accent.r, accent.g, accent.b, accent.a * fade));
		Ring(mesh, 15f, 15f, ink);
		Ring(mesh, 13.5f, 2.5f, bright);
		if (_urgent)
		{
			Bar(mesh, 4f, -2f, 8f, urgentColor);
			Bar(mesh, 4f, -8f, -4f, white);
		}
		else
		{
			Ring(mesh, 4f, 4f, white);
		}

		var offScreen = _direction != Vector2.zero;
		var axis = offScreen ? _direction : Vector2.up;
		var centre = axis * (30f + (3f * fade));
		Arrow(mesh, offScreen ? _direction : Vector2.down, centre, ink, accent);
	}

	private static void Arrow(VertexHelper mesh, Vector2 forward, Vector2 centre, Color shadow, Color fill)
	{
		var side = new Vector2(-forward.y, forward.x);
		Quad(mesh, centre + (forward * 13f), centre - (forward * 10f) + (side * 11f),
			centre - (forward * 5f), centre - (forward * 10f) - (side * 11f), shadow);
		Quad(mesh, centre + (forward * 8f), centre - (forward * 6f) + (side * 7f),
			centre - (forward * 3f), centre - (forward * 6f) - (side * 7f), fill);
	}

	private static void Bar(VertexHelper mesh, float width, float bottom, float top, Color tint)
	{
		var half = width * 0.5f;
		Quad(mesh, new Vector2(-half, bottom), new Vector2(-half, top), new Vector2(half, top), new Vector2(half, bottom), tint);
	}

	private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
	{
		var start = mesh.currentVertCount;
		mesh.AddVert(a, tint, Vector2.zero);
		mesh.AddVert(b, tint, Vector2.zero);
		mesh.AddVert(c, tint, Vector2.zero);
		mesh.AddVert(d, tint, Vector2.zero);
		mesh.AddTriangle(start, start + 1, start + 2);
		mesh.AddTriangle(start, start + 2, start + 3);
	}

	private static void Ring(VertexHelper mesh, float radius, float thickness, Color tint)
	{
		var start = mesh.currentVertCount;
		for (var i = 0; i < Segments; i++)
		{
			mesh.AddVert(UnitCircle[i] * radius, tint, Vector2.zero);
			mesh.AddVert(UnitCircle[i] * (radius - thickness), tint, Vector2.zero);
			var a = start + (i * 2);
			var b = start + (((i + 1) % Segments) * 2);
			mesh.AddTriangle(a, a + 1, b);
			mesh.AddTriangle(b, a + 1, b + 1);
		}
	}

	private static Vector2[] BuildCircle()
	{
		var circle = new Vector2[Segments];
		for (var i = 0; i < Segments; i++)
		{
			var angle = i * 2f * Mathf.PI / Segments;
			circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
		}
		return circle;
	}
}
