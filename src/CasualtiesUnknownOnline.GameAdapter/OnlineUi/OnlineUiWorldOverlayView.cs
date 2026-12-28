using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>Project onto the game's canvas once. Positions and label extents use its local
/// coordinates, so the UI scale applies to markers and their margins together.</summary>
internal sealed class OnlineUiWorldOverlayView
{
	/// <summary>The layer's object name in the scene.</summary>
	internal const string LayerName = "CUO Online UI World Overlay";

	/// <summary>The margin markers keep from the screen's edge, in the canvas's own units — the IMGUI
	/// overlay's own 52 px, which the rule and the arrow box need to be different for (the arrow keeps an
	/// inner padding from the edge, where the game's UI can sit).</summary>
	internal const float ScreenEdgeMargin = 52f;

	internal const float ArrowBoxSize = 32f;

	/// <summary>The gap between the arrow's box and the label under it.</summary>
	internal const float ArrowLabelGap = 4f;

	internal const float ArrowLabelHeight = 20f;

	internal const float PingLabelHeight = 20f;

	/// <summary>The gap between the ping's mark and the pinger's name under it.</summary>
	internal const float PingLabelOffsetY = 32f;

	/// <summary>The gap between the network readout and the launcher.</summary>
	internal const float HudMargin = 8f;

	internal const float HudRowHeight = 20f;

	internal const float HudWidth = 220f;

	/// <summary>The spectator strip's width: wide enough for a member name and three vitals on one line.</summary>
	internal const float SpectatorStripWidth = 420f;

	private readonly GameObject _root;
	private readonly RectTransform _rect;
	private readonly Canvas? _canvas;
	private readonly OnlineUiControlTypography _typography;
	private readonly TextMeshProUGUI _hudRtt;
	private readonly TextMeshProUGUI _hudStatus;
	private readonly TextMeshProUGUI _spectatorStrip;
	private readonly List<Marker> _markers = [];
	private readonly List<Marker> _memberMarkers = [];
	private readonly OffScreenMarkerLayout _edges = new();

	/// <summary>Which one-shot reports have already been written: three separate bools pushed this type over the boolean-state gate, and a set of names says the same thing with one field.</summary>
	private readonly ReportOnce _reports;

	private bool _hudShown;
	private bool _statusShown;
	private bool _spectatorStripShown;
	private string? _spectatorStripText;

	private OnlineUiWorldOverlayView(
		ILogger log,
		GameObject root,
		RectTransform rect,
		Canvas? canvas,
		OnlineUiControlTypography typography,
		TextMeshProUGUI hudRtt,
		TextMeshProUGUI hudStatus,
		TextMeshProUGUI spectatorStrip)
	{
		_reports = new ReportOnce(log);
		_root = root;
		_rect = rect;
		_canvas = canvas;
		_typography = typography;
		_hudRtt = hudRtt;
		_hudStatus = hudStatus;
		_spectatorStrip = spectatorStrip;
	}

	/// <summary>
	/// Builds the overlay layer under CUO's canvas and puts it FIRST among the canvas's children, so the
	/// marker labels draw behind the launcher, the window and the two panels. Its font — and the size ladder
	/// every label on it uses — come from the game's own row prefab, read through the same
	/// <see cref="OnlineUiControlFactory.ReadRowTemplate"/> the window and the panels read.
	/// </summary>
	internal static OnlineUiWorldOverlayView Create(Transform parent, ILogger log)
	{
		var root = new GameObject(LayerName, typeof(RectTransform));
		root.transform.SetParent(parent, worldPositionStays: false);
		var rect = (RectTransform)root.transform;
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.pivot = new Vector2(0.5f, 0.5f);
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;

		OnlineUiControlFactory.ReadRowTemplate(root.transform, out var typography, out _, out _, out _);

		var right = OnlineUiLauncherView.RightInset + OnlineUiLauncherView.Width + HudMargin;
		const float top = OnlineUiLauncherView.TopMargin + (OnlineUiLauncherView.Height - HudRowHeight) / 2f;
		var hud = OnlineUiWorldOverlayParts.CreateHudLabel("Network HUD", root.transform, typography, new Vector2(-right, -top), new Vector2(HudWidth, HudRowHeight));
		var status = OnlineUiWorldOverlayParts.CreateHudLabel("Session Status", root.transform, typography, new Vector2(-right, -(top + HudRowHeight)), new Vector2(HudWidth, HudRowHeight));
		status.gameObject.SetActive(false);
		// The watched player's vitals while spectating: bottom-centre, clear of the game's own bottom-left icons.
		var spectacle = OnlineUiWorldOverlayParts.CreateBottomLabel("Spectator Strip", root.transform, typography, HudMargin, new Vector2(SpectatorStripWidth, HudRowHeight));

		var view = new OnlineUiWorldOverlayView(
			log,
			root,
			rect,
			root.GetComponentInParent<Canvas>()?.rootCanvas,
			typography,
			hud,
			status,
			spectacle);
		// Behind CUO's own panels: the canvas's other children are built after this one, and a nameplate
		// over an open window would be the wrong way round.
		root.transform.SetAsFirstSibling();
		return view;
	}

	/// <summary>Applies one frame's overlay: the readout and the markers, each written only where it
	/// differs from what is already shown.</summary>
	internal void Apply(OnlineUiWorldOverlay overlay)
	{
		ApplyHud(overlay.Hud);
		ApplySpectatorStrip(overlay.SpectatorStrip);
		ApplyMarkers(overlay.Markers);
	}

	internal void Destroy() => Object.Destroy(_root);

	private void ApplyHud(OnlineUiNetworkHud? hud)
	{
		var shown = hud is not null;
		if (_hudShown != shown)
		{
			_hudShown = shown;
			_hudRtt.gameObject.SetActive(shown);
		}

		if (hud is not { } model)
		{
			if (_statusShown)
			{
				_statusShown = false;
				_hudStatus.gameObject.SetActive(false);
			}

			return;
		}

		OnlineUiWorldOverlayParts.SetText(_hudRtt, model.RttText);
		_hudRtt.color = OnlineUiWorldOverlayParts.ToColor(model.RttColor);

		// The status line exists only while the plugin's own delayed-notification window says so: the model
		// says "nothing to show" with a null text, and the label waits instead of being rebuilt.
		var statusShown = !string.IsNullOrEmpty(model.StatusText);
		if (_statusShown != statusShown)
		{
			_statusShown = statusShown;
			_hudStatus.gameObject.SetActive(statusShown);
		}

		if (statusShown)
		{
			OnlineUiWorldOverlayParts.SetText(_hudStatus, model.StatusText!);
			_hudStatus.color = OnlineUiWorldOverlayParts.ToColor(model.StatusColor);
		}
	}

	/// <summary>
	/// Places one marker per model entry, in order: the ones this view already has are reused (a marker
	/// moves every frame, so its labels are what is kept and its text is written only when it changed), the
	/// rest are built, and anything the model dropped is hidden rather than destroyed — a player walking out
	/// of the roster and back must not rebuild labels every time.
	///
	/// <para>
	/// A marker the canvas cannot answer for is SKIPPED, not the end of the pass: the pool is filled by its
	/// own cursor, so one unprojectable world point hides that one marker and leaves every other one — the
	/// nameplates and the pings alike — where it belongs. The IMGUI pass projected the two families in two
	/// passes and could not couple them; this keeps the same independence.
	/// </para>
	/// </summary>
	/// <summary>
	/// The watched player's strip: shown only while the model carries one, so leaving spectator mode (or stopping the
	/// watch) clears it the same frame the model drops it. The text is written where it differs.
	/// </summary>
	private void ApplySpectatorStrip(string? text)
	{
		var shown = !string.IsNullOrEmpty(text);
		if (_spectatorStripShown != shown)
		{
			_spectatorStripShown = shown;
			_spectatorStrip.gameObject.SetActive(shown);
		}

		if (shown && !string.Equals(_spectatorStripText, text, StringComparison.Ordinal))
		{
			_spectatorStripText = text;
			OnlineUiWorldOverlayParts.SetText(_spectatorStrip, text!);
			_spectatorStrip.color = new Color(0.82f, 0.87f, 0.92f, 1f);
		}
	}

	private void ApplyMarkers(IReadOnlyList<OnlineUiWorldMarker> markers)
	{
		// A frame the surface never built (the struct's default value) carries no list at all: nothing to
		// show, which is the state an empty list is in.
		_memberMarkers.Clear();
		_edges.Clear();
		if (markers is null || markers.Count == 0 || NativeWorldUi.CoversWorld(PlayerCamera.main))
		{
			HideMarkersFrom(0);
			return;
		}

		// Unity object — == (a destroyed camera is not null by the C# rule, and a marker placed with a dead
		// camera would land wherever the transform happens to be). The lookup is asked per frame rather than
		// cached: the surface outlives the scene its camera belongs to, so a destroyed one must be
		// re-resolved instead of held.
		var camera = Camera.main;
		var bounds = _rect.rect;
		var placed = 0;
		if (camera != null)
		{
			for (var index = 0; index < markers.Count; index++)
			{
				if (!TryProject(camera, bounds, markers[index], out var point))
				{
					continue;
				}

				var marker = placed < _markers.Count ? _markers[placed] : AddMarker();
				Place(marker, markers[index], point, bounds);
				if (markers[index] is { Kind: OnlineUiWorldMarkerKind.Nameplate, MemberId: > 0 } member)
				{
					marker.MemberId = member.MemberId;
					_memberMarkers.Add(marker);
				}
				placed++;
			}
		}
		else
		{
			ReportMissingCamera();
		}

		HideMarkersFrom(placed);
	}

	/// <summary>Hides every pooled marker from <paramref name="first"/> on — the tail a frame does not
	/// fill.</summary>
	private void HideMarkersFrom(int first)
	{
		for (var index = first; index < _markers.Count; index++)
		{
			_markers[index].Hide();
		}
	}

	/// <summary>One line per surface, at Debug: the game has no main camera while a menu is up, which is the
	/// ordinary state before a run loads, so this must be neither a warning nor a line per frame.</summary>
	private void ReportMissingCamera() =>
		_reports.Debug("missing-camera", "Online UI world overlay: the game has no main camera yet — the markers wait for one.");

	/// <summary>
	/// One warning per surface: the canvas refused a world point, so that marker is hidden rather than
	/// placed. A warning, once, because this is the one branch that makes a marker vanish while the game
	/// runs, and the likely reason (a canvas mode whose camera cannot see the point) is worth a line.
	/// </summary>
	private void ReportRefusedProjection() =>
		_reports.Warning(
			"refused-projection",
			"Online UI world overlay: CUO's canvas could not map a world point onto itself — that marker is hidden for this frame; check the canvas's render mode against the camera the game is using.");

	/// <summary>
	/// One warning per surface: a label is wider than the screen room there is for it, so the rule pinned it
	/// to the canvas's centre and the text runs under both edges.
	/// </summary>
	private void ReportLabelPinned(float labelWidth, float canvasWidth) =>
		_reports.Warning(
			"pinned-label",
			$"Online UI world overlay: a marker label needs {labelWidth:F0} units but the canvas is {canvasWidth:F0} wide, so it is pinned to the centre and its text runs under both edges; the marker's own box stays inside the screen.");

	/// <summary>
	/// A world position as a point in the canvas, in the canvas's OWN units and in the top-left-origin
	/// convention <see cref="OffScreenArrowGeometry"/> and <see cref="NameplateLayout"/> are written in.
	/// False means the canvas cannot answer for this point (its transform is not on a plane the screen
	/// point maps onto), which is a marker that has nowhere to go this frame.
	/// </summary>
	private bool TryProject(Camera camera, Rect bounds, in OnlineUiWorldMarker marker, out Vector2 point)
	{
		var screen = camera.WorldToScreenPoint(new Vector3(marker.X, marker.Y, 0f));
		var cameraOfCanvas = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, new Vector2(screen.x, screen.y), cameraOfCanvas, out var local))
		{
			point = default;
			ReportRefusedProjection();
			return false;
		}

		// The layer's own rect IS the screen (CUO's canvas covers the game's), so its bounds are the screen
		// in canvas units and the Y flip is the difference between a canvas (Y up, origin at the pivot) and
		// the geometry rules (Y down, origin at the top-left).
		point = new Vector2(local.x - bounds.xMin, bounds.yMax - local.y);
		return true;
	}

	private void Place(Marker item, in OnlineUiWorldMarker marker, Vector2 point, Rect bounds)
	{
		var placement = OffScreenArrowGeometry.Place(point.x, point.y, bounds.width, bounds.height, ScreenEdgeMargin);
		var color = OnlineUiWorldOverlayParts.ToColor(marker.Color);
		if (placement.Direction == OffScreenArrowDirection.None)
		{
			if (marker.Kind == OnlineUiWorldMarkerKind.Nameplate)
			{
				// Above the head: the Runtime's own box, so the gap between the name and the head stays the
				// rule's rather than this view's.
				var box = NameplateLayout.AboveHead(placement.X, placement.Y);
				item.HideShape();
				item.Label(marker.OnScreenText, color, _typography.SizeOf(OnlineUiTextStyle.Default));
				// The on-screen form has the same edge problem (the ticket's item 3): a head near a border takes
				// its box with it, so the box is clamped by the same rule rather than only the off-screen label.
				// Horizontal only: the escape the ticket reports is sideways, and the box above a head cannot
				// leave the top of the screen while the head itself is inside the guarded rectangle.
				var centre = OnlineUiWorldOverlayParts.Centre(box.X, box.Y, box.Width, box.Height);
				var clampedX = OffScreenLabelGeometry.Place(centre.x, centre.y, box.Width, box.Height, bounds.width, bounds.height, ScreenEdgeMargin).X;
				item.PlaceLabel(new Vector2(clampedX, centre.y), new Vector2(box.Width, box.Height), bounds);
				return;
			}

			// A ping draws its own mark at the point and the pinger's name under it.
			item.Shape.Show(marker, color, point, bounds, Vector2.zero);
			item.Label(marker.OnScreenText, color, _typography.SizeOf(OnlineUiTextStyle.Muted));
			// The same edge problem as the other two labels: a ping near a border takes its name off the screen.
			var pingWidth = item.LabelTextWidth();
			var below = placement.Y + PingLabelOffsetY + (PingLabelHeight * 0.5f);
			var pingY = below + (PingLabelHeight * 0.5f) <= bounds.height - ScreenEdgeMargin
				? below : placement.Y - ScreenEdgeMargin - (PingLabelHeight * 0.5f);
			var pingLabel = OffScreenLabelGeometry.Place(
				placement.X,
				pingY,
				pingWidth,
				PingLabelHeight,
				bounds.width,
				bounds.height,
				ScreenEdgeMargin);
			if (pingLabel.Pinned)
			{
				ReportLabelPinned(pingWidth, bounds.width);
			}

			item.PlaceLabel(new Vector2(pingLabel.X, pingLabel.Y), new Vector2(pingWidth, PingLabelHeight), bounds);
			return;
		}

		var bearing = OffScreenArrowGeometry.Bearing(point.x, point.y, bounds.width, bounds.height);
		item.Label(marker.OffScreenText, color, _typography.SizeOf(OnlineUiTextStyle.Muted));
		var labelWidth = item.LabelTextWidth();
		var labelHeight = ArrowLabelHeight;
		var radius = marker.Kind == OnlineUiWorldMarkerKind.LocationPing ? PingLabelOffsetY : (ArrowBoxSize * 0.5f) + ArrowLabelGap;
		var (arrow, label) = _edges.Reserve(placement, bounds.width, bounds.height, ScreenEdgeMargin, radius, labelWidth, labelHeight);
		item.Shape.Show(marker, color, new Vector2(arrow.X, arrow.Y), bounds, new Vector2(bearing.X, bearing.Y));
		if (label.Pinned)
		{
			ReportLabelPinned(labelWidth, bounds.width);
		}

		item.PlaceLabel(new Vector2(label.X, label.Y), new Vector2(labelWidth, labelHeight), bounds);
	}

	// Read the actual placed rectangles, including edge collision avoidance and UI scale.
	// Labels stay pass-through for normal aiming, pickup and dragging.
	internal ulong MemberAtScreenPoint(float x, float y)
	{
		if (!_root || !_root.activeInHierarchy || NativeWorldUi.CoversWorld(PlayerCamera.main))
		{
			return 0;
		}

		var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
		var point = new Vector2(x, y);
		for (var i = _memberMarkers.Count - 1; i >= 0; i--)
		{
			var marker = _memberMarkers[i];
			if (marker.Contains(point, camera))
			{
				return marker.MemberId;
			}
		}
		return 0;
	}

	private Marker AddMarker()
	{
		var marker = new Marker(_root.transform, _typography);
		_markers.Add(marker);
		return marker;
	}

	private sealed class Marker
	{
		internal WorldMarkerGraphic Shape { get; }
		internal ulong MemberId { get; set; }

		internal bool Contains(Vector2 point, Camera? camera)
		{
			if (_label.isActiveAndEnabled && _label.color.a > 0f
				&& RectTransformUtility.RectangleContainsScreenPoint(_label.rectTransform, point, camera))
			{
				return true;
			}

			// The mesh shares its larger drawing area with ping rings. Only the arrow itself is a target.
			return Shape.isActiveAndEnabled && Shape.color.a > 0f
				&& RectTransformUtility.ScreenPointToLocalPointInRectangle(Shape.rectTransform, point, camera, out var local)
				&& local.sqrMagnitude <= ArrowBoxSize * ArrowBoxSize * 0.25f;
		}
		private readonly TextMeshProUGUI _label;
		private string _labelText = "\0";
		private float _labelSize = float.NaN;

		internal Marker(Transform parent, OnlineUiControlTypography typography)
		{
			Shape = WorldMarkerGraphic.Create(parent);
			_label = OnlineUiWorldOverlayParts.CreateLabel("Marker Label", parent, typography, TextAlignmentOptions.Center);
			Hide();
		}

		internal void Hide()
		{
			HideShape();
			if (_label.gameObject.activeSelf)
			{
				_label.gameObject.SetActive(false);
			}
		}

		internal void HideShape()
		{
			if (Shape.gameObject.activeSelf)
			{
				Shape.gameObject.SetActive(false);
			}
		}

		internal float LabelTextWidth() => OnlineUiControlSizing.CaptionTextWidth(_label);

		internal void Label(string text, Color color, float size)
		{
			if (!_label.gameObject.activeSelf)
			{
				_label.gameObject.SetActive(true);
			}

			if (_labelText != text)
			{
				_labelText = text;
				_label.text = text;
			}

			if (!_labelSize.Equals(size))
			{
				_labelSize = size;
				_label.fontSize = size;
			}

			_label.color = color;
		}

		internal void PlaceLabel(Vector2 centre, Vector2 size, Rect bounds)
		{
			Place(_label, centre, size, bounds);
			_label.enabled = !RemoteLiquidTransferPanel.OverlapsPicker(_label.rectTransform);
		}

		/// <summary>A label's own box: the centre it is centered on, its size, and where that centre is in
		/// the layer's local space (the bounds' Y grows UP, the geometry rules' Y grows down).</summary>
		private static void Place(TextMeshProUGUI label, Vector2 centre, Vector2 size, Rect bounds)
		{
			var rect = (RectTransform)label.transform;
			rect.sizeDelta = size;
			rect.localPosition = new Vector3(bounds.xMin + centre.x, bounds.yMax - centre.y, 0f);
		}
	}
}
