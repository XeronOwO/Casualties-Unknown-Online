using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>
/// One CUO panel on the game's own canvas (ticket online-ui-art-and-controls-overhaul, S5): the in-world
/// player context menu, and independent status/action HUDs. They share the same shape —
/// a titled panel of the game's own row controls — and therefore the same view.
///
/// <para>
/// It is the window's shell without the window: the frame reads the game's own row prefab for its sprite,
/// <c>Image.type</c> and pixels-per-unit multiplier, every label takes that prefab's font and size, and the
/// rows go through the same <see cref="OnlineUiWindowRowView"/> controls the pages use (a control is reused
/// when its kind and id still match, written only where it changed, destroyed when the model drops it).
/// The panel's height is its content's; its width is the model's.
/// </para>
///
/// <para>
/// Where it hangs is the model's: docked at a canvas edge, below its top edge, or at the screen point the
/// player clicked, placed through the Runtime's own clamp
/// (<see cref="OnlineUiPanelPlacement"/>) once the panel has been laid out — the same split the window
/// makes with its wrapping rule.
/// </para>
///
/// <para>
/// The pointer over the panel's rect is POLLED and reported as a flip, for the reason the launcher and the
/// window poll: uGUI's enter/exit callbacks fire on movement, and both world input paths judge the click by
/// where the pointer is. Which two intents a flip reports is the caller's, because each panel is its own
/// fact in the census.
/// </para>
/// </summary>
internal sealed class OnlineUiPanelView
{
	/// <summary>The gap between the panel's frame and its contents.</summary>
	internal const float ContentPadding = 6f;

	internal const float LineSpacing = 4f;

	internal const float TitleHeight = 24f;

	internal const float CloseWidth = 22f;

	internal const float CloseHeight = 20f;


	internal const float TopCenterMargin = 52f;

	internal const float BottomCenterMargin = 76f;

	/// <summary>
	/// The widest a panel may grow to fit its TITLE. A name longer than this ellipsizes rather than widening the menu
	/// across the screen; the cap is a view constant because it is a presentation limit, not a model fact.
	/// </summary>
	internal const float MaxTitleFitWidth = 420f;

	/// <summary>The horizontal room the title bar gives away before its text starts: the left inset plus the close
	/// control and the gap before it (the stretch the title itself gets).</summary>
	private const float TitleInsets = 4f + CloseWidth + 6f;

	/// <summary>The pad after the measured text, so a name that exactly fits is not clipped by the last glyph's bearing.</summary>
	private const float TitleRightPadding = 6f;

	/// <summary>The height of an empty model row — the panel's breathing room.</summary>
	private const float GapHeight = 8f;

	internal const string CloseCaption = "×";

	/// <summary>The panel's frame tint, laid over the game's own sprite so the shape is the game's and the
	/// surface is CUO's — the pair the window's frame uses.</summary>
	private static readonly Color PanelTint = OnlineUiControlFactory.Gray(OnlineUiWindowLayout.PanelShade);

	private readonly Action<OnlineUiIntent> _report;
	private readonly OnlineUiIntentKind _hoverEntered;
	private readonly OnlineUiIntentKind _hoverLeft;
	private readonly GameObject _root;
	private readonly RectTransform _rect;
	private readonly Canvas? _canvas;
	private readonly RectTransform _titleBar;
	private readonly TextMeshProUGUI _title;
	private readonly OnlineUiControlTypography _typography;
	private readonly OnlineUiRowReconciler _rows;

	private OnlineUiControlView? _close;
	private string _closeId = "\0";
	private string _titleText = "\0";

	/// <summary>True for the frame whose title text changed, so the label's mesh is rebuilt once after the width is settled.</summary>
	private bool _textChanged;
	private bool _hovered;
	private float _width = float.NaN;
	private OnlineUiPanelAnchor? _anchor;
	private Vector2 _point;

	private OnlineUiPanelView(
		ILogger log,
		Action<OnlineUiIntent> report,
		OnlineUiIntentKind hoverEntered,
		OnlineUiIntentKind hoverLeft,
		GameObject root,
		RectTransform rect,
		Canvas? canvas,
		RectTransform titleBar,
		TextMeshProUGUI title,
		OnlineUiControlTypography typography,
		Sprite? rowSprite,
		Image.Type rowImageType,
		float rowPixelsPerUnit)
	{
		var views = new OnlineUiViewSource(log, "Online UI panel", typography, report);
		_report = report;
		_hoverEntered = hoverEntered;
		_hoverLeft = hoverLeft;
		_root = root;
		_rect = rect;
		_canvas = canvas;
		_titleBar = titleBar;
		_title = title;
		_typography = typography;
		_rows = new OnlineUiRowReconciler(root.transform, views, LineSpacing, GapHeight,
			rowSprite, rowImageType, rowPixelsPerUnit);
	}

	/// <summary>Builds a panel under CUO's canvas. It starts hidden: a frame that carries a panel model is
	/// what shows it. <paramref name="hoverEntered"/> and <paramref name="hoverLeft"/> are the two intents
	/// this panel's pointer flips report.</summary>
	internal static OnlineUiPanelView Create(
		string name,
		Transform parent,
		ILogger log,
		Action<OnlineUiIntent> report,
		OnlineUiIntentKind hoverEntered,
		OnlineUiIntentKind hoverLeft)
	{
		var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter))
		{
			// The game's pointer-over-UI gate asks the layer (OnlineUiSurfaceParts.UiLayer): a panel on the default layer is invisible to
			// it and a click on its blank area reaches the world.
			layer = OnlineUiSurfaceParts.UiLayer,
		};
		root.transform.SetParent(parent, worldPositionStays: false);
		var rect = (RectTransform)root.transform;
		rect.localScale = Vector3.one;

		OnlineUiControlFactory.ReadRowTemplate(root.transform, out var typography, out var sprite, out var imageType, out var pixelsPerUnit);

		var panel = root.GetComponent<Image>();
		var playerMenu = hoverEntered == OnlineUiIntentKind.ContextMenuHoverEntered;
		if (playerMenu)
		{
			var ui = GlobalDark.main;
			panel.color = OnlineUiControlFactory.WorldBackdrop(ui != null ? ui.hoverDescriptionBackground : null);
			typography = typography with { Size = Mathf.Min(typography.Size, 18f), IsPlayerMenu = true };
		}
		else
		{
			OnlineUiControlFactory.MakeFrame(root, sprite, imageType, pixelsPerUnit, PanelTint);
		}

		// The panel is a raycast target on purpose: a click inside it belongs to CUO's surface and must not
		// fall through to the game's menu or the world behind it.
		panel.raycastTarget = true;

		var layout = root.GetComponent<VerticalLayoutGroup>();
		layout.padding = new RectOffset((int)ContentPadding, (int)ContentPadding, (int)ContentPadding, (int)ContentPadding);
		layout.spacing = playerMenu ? 1f : LineSpacing;
		layout.childAlignment = TextAnchor.UpperLeft;
		layout.childControlWidth = true;
		layout.childControlHeight = true;
		layout.childForceExpandWidth = true;
		layout.childForceExpandHeight = false;

		// The width is the model's and the height is the content's, which is what the fitter is for.
		var fitter = root.GetComponent<ContentSizeFitter>();
		fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
		fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

		var titleBar = OnlineUiSurfaceParts.CreateRect("Title Bar", root.transform, typeof(Image), typeof(LayoutElement));
		var titleImage = titleBar.GetComponent<Image>();
		titleImage.color = OnlineUiControlFactory.Gray(OnlineUiWindowLayout.HeadingShade);
		titleImage.raycastTarget = true;
		var titleLayout = titleBar.GetComponent<LayoutElement>();
		titleLayout.minHeight = TitleHeight;
		titleLayout.preferredHeight = TitleHeight;

		var title = OnlineUiSurfaceParts.CreateLabel("Title", titleBar, typography, OnlineUiTextStyle.Title);
		OnlineUiSurfaceParts.Stretch(title.rectTransform, 4f, 4f, 0f, 0f);
		title.alignment = TextAlignmentOptions.MidlineLeft;

		var view = new OnlineUiPanelView(
			log,
			report,
			hoverEntered,
			hoverLeft,
			root,
			rect,
			root.GetComponentInParent<Canvas>()?.rootCanvas,
			titleBar,
			title,
			typography,
			sprite,
			imageType,
			pixelsPerUnit);
		view.SetVisible(false);
		return view;
	}

	/// <summary>Shows or hides the whole panel; a hidden panel is still there, so reopening it does not
	/// rebuild its controls.</summary>
	internal void SetVisible(bool visible)
	{
		if (_root.activeSelf != visible)
		{
			_root.SetActive(visible);
		}
	}

	/// <summary>Applies one frame's model: the title, the close control, the rows and the panel's own
	/// placement, each written only where it differs from what is already shown.</summary>
	internal void Apply(OnlineUiPanelModel model)
	{
		if (_titleText != model.Title)
		{
			_titleText = model.Title;
			_title.text = model.Title;
			_textChanged = true;
		}

		// The title is ONE line: a name longer than the bar ends in an ellipsis instead of wrapping onto a second line that the first
		// action row would draw over (the reported "it wraps, behind the medical button"). The flags are set once per change, because TMP rebuilds its
		// mesh when either moves and a per-frame write would rebuild every frame.
		if (_title.enableWordWrapping)
		{
			_title.enableWordWrapping = false;
		}

		if (_title.overflowMode != TextOverflowModes.Ellipsis)
		{
			_title.overflowMode = TextOverflowModes.Ellipsis;
		}

		ApplyClose(model.CloseId);

		// A panel with NO title text and no close control has nothing to put in the bar, so the bar is hidden rather than drawn as an empty
		// grey strip (the user's report: "the first line is a grey rectangle I do not think needs to stay"). The context menu keeps its name
		// in row flow so the heading stays visibly separated from the actions.
		var hasBar = model.Title.Length > 0 || model.CloseId.Length > 0;
		if (_titleBar.gameObject.activeSelf != hasBar)
		{
			_titleBar.gameObject.SetActive(hasBar);
		}

		bool rowsChanged;
		if (model.Anchor == OnlineUiPanelAnchor.Point && _rect.parent is RectTransform screen)
		{
			var inset = 2f * ContentPadding;
			var available = Mathf.Max(1f, Mathf.Min(MaxTitleFitWidth, screen.rect.width - 2f * OnlineUiPanelPlacement.ScreenMargin) - inset);
			rowsChanged = _rows.Apply(model.Rows, available, packInline: false);
			ApplyWidth(_rows.FitMenuColumn(model.Rows, model.Width - inset, available) + inset);
		}
		else if (model.Width == 0f && model.Rows.Count == 1 && _rect.parent is RectTransform parent)
		{
			// Wrap only when the actual captions exceed the available canvas, then hug the measured row.
			var available = Mathf.Max(1f, parent.rect.width - 4f * ContentPadding);
			rowsChanged = _rows.Apply(model.Rows, available, packInline: false);
			ApplyWidth(_rows.ButtonRowWidth + 2f * ContentPadding);
		}
		else
		{
			ApplyWidth(TitleFitWidth(model));
			rowsChanged = _rows.Apply(model.Rows, ContentWidth, packInline: false);
			ApplyWidth(ContentFitWidth(model));
		}

		if (rowsChanged)
		{
			// Only the ORDER is repaired here, for the same reason the window's page repairs nothing else:
			// every size a row's group reads is declared to it as a LayoutElement value, which uGUI marks its
			// own layout dirty for. The one rebuild this panel needs is in PlaceAtPoint, where the panel's own
			// height is read.
			_rows.Reorder();
			_titleBar.SetSiblingIndex(_typography.IsPlayerMenu ? 0 : Mathf.Min(1, _root.transform.childCount - 1));
		}

		ApplyAnchor(model);

		if (_anchor == OnlineUiPanelAnchor.Point)
		{
			_point = new Vector2(model.X, model.Y);
			PlaceAtPoint();
		}

		if (_textChanged)
		{
			// The title stretches to the title bar's laid-out width. Flush the parent layout after the final panel width and rows are applied,
			// then build TMP's glyph mesh; building it before the canvas pass leaves the active title with an empty mesh.
			Canvas.ForceUpdateCanvases();
			_title.ForceMeshUpdate();
			_textChanged = false;
		}
	}

	/// <summary>
	/// Polls the pointer against the panel's rect and queues the hover fact when it flips. It runs while
	/// the panel is hidden too, so closing it under the pointer still reports the pointer as out.
	/// </summary>
	internal void PollPointer(Queue<OnlineUiIntent> intents)
	{
		var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
		var hovered = _root.activeInHierarchy
			&& RectTransformUtility.RectangleContainsScreenPoint(_rect, Input.mousePosition, camera);
		if (hovered == _hovered)
		{
			return;
		}

		_hovered = hovered;
		intents.Enqueue(new OnlineUiIntent(hovered ? _hoverEntered : _hoverLeft));
	}

	internal void Destroy() => Object.Destroy(_root);

	/// <summary>
	/// The close control is chrome, so the surface builds it; its id comes from the model and its meaning
	/// is the plugin's. A model that carries no id (the context menu) has none — an element with an empty
	/// id reports nothing, which is exactly what a close control nobody asked for should do.
	/// </summary>
	private void ApplyClose(string closeId)
	{
		if (_closeId == closeId)
		{
			return;
		}

		_closeId = closeId;
		if (_close != null)
		{
			_close.Destroy();
			_close = null;
		}

		if (closeId.Length == 0)
		{
			OnlineUiSurfaceParts.Stretch(_title.rectTransform, 4f, 4f, 0f, 0f);
			return;
		}

		_close = OnlineUiControlView.Create(
			OnlineUiElementModel.Button(closeId, CloseCaption, CloseWidth),
			_titleBar,
			_typography,
			_report);
		var closeRect = (RectTransform)_close.Root.transform;
		closeRect.anchorMin = new Vector2(1f, 0.5f);
		closeRect.anchorMax = new Vector2(1f, 0.5f);
		closeRect.pivot = new Vector2(1f, 0.5f);
		closeRect.anchoredPosition = new Vector2(-2f, 0f);
		closeRect.sizeDelta = new Vector2(CloseWidth, CloseHeight);
		OnlineUiSurfaceParts.Stretch(_title.rectTransform, 4f, CloseWidth + 6f, 0f, 0f);
	}

	/// <summary>
	/// The width this frame is drawn at: the model's own width, widened when the TITLE needs more room and capped so an
	/// extreme name ellipsizes instead of growing the panel across the screen.
	/// <para>
	/// The measurement happens here because TMP and the font live here; the runtime model stays a plain value
	/// (`docs/backlog/review/…` for the surface's own record: the model owns the width, the view owns what fits in it).
	/// </para>
	/// </summary>
	private float TitleFitWidth(OnlineUiPanelModel model)
	{
		var available = model.Width - TitleInsets;
		// Unconstrained, not "in a 0×TitleHeight box": TMP answers the preferred size of the STRING here, and the sized overload lays the
		// text out in the box it is given — with width 0 and an ellipsis it measured nothing, which is how the title went blank.
		var preferred = _title.GetPreferredValues(model.Title).x;
		var needed = preferred + TitleInsets + TitleRightPadding;
		return needed <= available
			? model.Width
			: Mathf.Min(needed, Mathf.Max(model.Width, MaxTitleFitWidth));
	}

	/// <summary>
	/// The panel's width: the model's own width as a floor, raised when a plain text row needs more room, and
	/// capped by <see cref="MaxTitleFitWidth"/>. This is only panel sizing; labeled controls still align to the
	/// trailing inset of their own row.
	/// </summary>
	private float ContentFitWidth(OnlineUiPanelModel model)
	{
		var widest = 0f;
		for (var rowIndex = 0; rowIndex < model.Rows.Count; rowIndex++)
		{
			var elements = model.Rows[rowIndex].Elements;
			for (var index = 0; index < elements.Count; index++)
			{
				var nameWidth = _rows.NameWidth(rowIndex, index, elements[index]);
				if (nameWidth > widest) { widest = nameWidth; }
			}
		}

		var needed = widest + TitleInsets + TitleRightPadding;
		return needed <= model.Width
			? TitleFitWidth(model)
			: Mathf.Max(TitleFitWidth(model), Mathf.Min(needed, MaxTitleFitWidth));
	}

	private void ApplyWidth(float width)
	{
		if (_width.Equals(width))
		{
			return;
		}

		_width = width;
		_rect.sizeDelta = new Vector2(width, 0f);
	}

	/// <summary>
	/// Docked panels hang from their named canvas edge; the point-anchored one is placed by
	/// <see cref="PlaceAtPoint"/> once its content is laid out.
	/// </summary>
	private void ApplyAnchor(OnlineUiPanelModel model)
	{
		if (_anchor == model.Anchor)
		{
			return;
		}

		_anchor = model.Anchor;
		if (model.Anchor == OnlineUiPanelAnchor.TopCenter)
		{
			_rect.anchorMin = new Vector2(0.5f, 1f);
			_rect.anchorMax = new Vector2(0.5f, 1f);
			_rect.pivot = new Vector2(0.5f, 1f);
			_rect.anchoredPosition = new Vector2(0f, -TopCenterMargin);
			return;
		}

		if (model.Anchor is OnlineUiPanelAnchor.BottomCenter or OnlineUiPanelAnchor.AboveBottomCenter)
		{
			_rect.anchorMin = new Vector2(0.5f, 0f);
			_rect.anchorMax = new Vector2(0.5f, 0f);
			_rect.pivot = new Vector2(0.5f, 0f);
			var offset = model.Anchor == OnlineUiPanelAnchor.AboveBottomCenter ? 48f : 0f;
			_rect.anchoredPosition = new Vector2(0f, BottomCenterMargin + offset);
			return;
		}

		_rect.anchorMin = new Vector2(0f, 0f);
		_rect.anchorMax = new Vector2(0f, 0f);
		_rect.pivot = new Vector2(0f, 1f);
	}

	/// <summary>
	/// Places the panel's TOP-LEFT corner at the model's screen point, clamped by the Runtime's rule. The
	/// layout is rebuilt first because the rule needs the panel's own height, and a
	/// <see cref="ContentSizeFitter"/> only writes it at the end of the frame, and the pointer is converted
	/// into the parent's space first so that the pointer, the panel's size and the screen are all in the
	/// canvas's OWN units — the surface is scaled by the game's UI scale, and a clamp that mixed pixels with
	/// canvas units would only hold at scale 1 (the independent review's F1).
	/// </summary>
	private void PlaceAtPoint()
	{
		if (_rect.parent is not RectTransform parent)
		{
			return;
		}

		LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
		var camera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, _point, camera, out var pointer))
		{
			return;
		}

		// The parent rect IS the screen for this surface (CUO's canvas covers the game's), so its own bounds
		// are the screen in canvas units, and the corner comes back relative to those bounds' bottom-left.
		var bounds = parent.rect;
		var corner = OnlineUiPanelPlacement.ForPointer(
			pointer.x - bounds.xMin,
			pointer.y - bounds.yMin,
			_rect.rect.width,
			_rect.rect.height,
			bounds.width,
			bounds.height);

		// The pivot IS the top-left corner, and a rect's local position is its pivot's — the anchors above
		// only decide what the rect is positioned against when the parent changes size.
		_rect.localPosition = new Vector3(bounds.xMin + corner.X, bounds.yMin + corner.Top, 0f);
	}

	/// <summary>The width the rows are wrapped against: the panel minus its own padding.</summary>
	private float ContentWidth => Mathf.Max(1f, _width - (2f * ContentPadding));
}
