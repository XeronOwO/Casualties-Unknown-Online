using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>Shared palette and IMGUI styles for the command overlay and mod controls.</summary>
internal static class OnlineUiTheme
{
	internal static readonly Color OverlayPanel = new(0.02f, 0.02f, 0.02f, 0.63f);
	internal static readonly Color Accent = new(0.94f, 0.8f, 0.45f, 1f);
	internal static readonly Color Muted = new(0.76f, 0.76f, 0.76f, 1f);
	internal static readonly Color Text = new(0.96f, 0.96f, 0.96f, 1f);
	internal static readonly Color Positive = new(0.56f, 0.89f, 0.66f, 1f);
	internal static readonly Color Warning = new(0.9f, 0.66f, 0.32f, 1f);
	internal static readonly Color Error = new(1f, 0.52f, 0.48f, 1f);

	private static GUIStyle? _button;
	private static GUIStyle? _transcript;
	private static GUIStyle? _rowHint;
	private static GUIStyle? _label;
	private static GUIStyle? _textField;

	internal static GUIStyle Transcript() => _transcript ??= new GUIStyle(RowHint())
	{
		alignment = TextAnchor.UpperLeft,
		wordWrap = true,
	};

	// User and mod text is literal. A tag in a message cannot resize or hide the transcript.
	internal static GUIStyle RowHint()
	{
		if (_rowHint is null)
		{
			_rowHint = new GUIStyle(GUI.skin.label)
			{
				fontSize = 15,
				richText = false,
				wordWrap = false,
				alignment = TextAnchor.MiddleLeft,
				clipping = TextClipping.Clip,
				padding = new RectOffset(),
				margin = new RectOffset(),
			};
			_rowHint.normal.textColor = Color.white;
			_rowHint.hover.textColor = Color.white;
		}

		return _rowHint;
	}

	internal static GUIStyle Label() => _label ??= new GUIStyle(GUI.skin.label)
	{
		fontSize = 13,
		wordWrap = true,
		normal = { textColor = Text },
	};

	internal static GUIStyle TextField() => _textField ??= new GUIStyle(GUI.skin.textField)
	{
		fontSize = 13,
		padding = new RectOffset(6, 6, 4, 4),
		normal = { textColor = Text },
	};

	internal static GUIStyle Button() => _button ??= new GUIStyle(GUI.skin.button)
	{
		fontSize = 13,
		alignment = TextAnchor.MiddleCenter,
		padding = new RectOffset(6, 6, 5, 5),
		margin = new RectOffset(),
		normal = { textColor = Text },
		hover = { textColor = Accent },
		active = { textColor = Accent },
	};

	internal static OnlineUiNativeRgba ToRgba(Color color) => new(color.r, color.g, color.b, color.a);

	internal static void DrawOverlayBackground(Rect rect, float alpha = 1f)
	{
		var color = OverlayPanel;
		color.a *= alpha;
		GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
	}
}
