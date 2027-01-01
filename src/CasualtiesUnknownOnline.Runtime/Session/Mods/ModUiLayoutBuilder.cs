using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>Translate one mod's declarations to the same rows and typed intents as the built-in pages.</summary>
internal sealed class ModUiLayoutBuilder(string prefix, Action<Action<OnlineUiIntent>, OnlineUiIntent> invoke) : IModUiLayout
{
	private List<OnlineUiElementModel>? _row;
	private bool _drawing;

	internal List<OnlineUiRowModel> Rows { get; } = [];
	internal Dictionary<string, Action<OnlineUiIntent>> Actions { get; } = [with(StringComparer.Ordinal)];

	internal void ApplyHelp(string? hint)
	{
		if (string.IsNullOrWhiteSpace(hint))
		{
			return;
		}
		for (var i = 0; i < Rows.Count; i++)
		{
			var row = Rows[i];
			var elements = new OnlineUiElementModel[row.Elements.Count];
			for (var j = 0; j < elements.Length; j++)
			{
				elements[j] = row.Elements[j] with { HoverText = hint };
			}
			Rows[i] = row with { Elements = elements };
		}
	}

	internal void Draw(Action<IModUiLayout> draw)
	{
		_drawing = true;
		try
		{
			draw(this);
		}
		finally
		{
			_drawing = false;
		}
	}

	internal string ScrollPageId { get; private set; } = "";

	public void ScrollPage(string id)
	{
		CheckDrawing();
		if (string.IsNullOrWhiteSpace(id) || ScrollPageId.Length != 0 || _row != null || Rows.Count != 0)
		{
			throw new ArgumentException("Specify one nonempty scroll page before drawing controls.");
		}
		ScrollPageId = id;
	}

	private static void ValidatePixels(byte[]? rgba, int edge)
	{
		if (edge is < 1 or > 256 || (rgba != null && rgba.Length != edge * edge * 4))
		{
			throw new ArgumentException("Expected a square RGBA32 preview of at most 256 pixels per side.");
		}
	}

	public void PreviewButton(string id, string text, byte[]? rgba, int edge, bool selected, Action clicked, Action requestPreview)
	{
		ValidatePixels(rgba, edge);
		var key = Key(id, clicked);
		if (requestPreview == null)
		{
			throw new ArgumentNullException(nameof(requestPreview));
		}
		Actions.Add(key, intent =>
		{
			if (intent.ControlId != key)
			{
				return;
			}
			if (intent.Kind == OnlineUiIntentKind.ControlInvoked)
			{
				invoke(_ => clicked(), intent);
			}
			else if (intent.Kind == OnlineUiIntentKind.PreviewRequested && rgba == null)
			{
				invoke(_ => requestPreview(), intent);
			}
		});
		Add(OnlineUiElementModel.Button(key, text ?? "", width: 232f, selected: selected) with
		{
			Kind = OnlineUiElementKind.PreviewButton,
			PreviewRgba = rgba,
			PreviewEdge = edge,
		});
	}

	public void Preview(byte[] rgba, int edge)
	{
		if (rgba == null)
		{
			throw new ArgumentNullException(nameof(rgba));
		}
		ValidatePixels(rgba, edge);
		Add(OnlineUiElementModel.Label("", width: 320f) with
		{
			Kind = OnlineUiElementKind.Preview,
			PreviewRgba = rgba,
			PreviewEdge = edge,
		});
	}

	public void Row(Action<IModUiLayout> draw)
	{
		CheckDrawing();
		if (_row is not null)
		{
			throw new InvalidOperationException("Mod UI rows cannot nest.");
		}

		_row = [];
		try
		{
			draw(this);
			if (_row.Count > 0)
			{
				// A caption beside a picture wraps inside the available column. Charging
				// its entire unwrapped width here would put it below the picture.
				var pictureWithText = _row is [{ Kind: OnlineUiElementKind.Preview }, { Kind: OnlineUiElementKind.Label }];
				Rows.Add(new OnlineUiRowModel(_row) { Inline = _row.Count > 1 && !pictureWithText });
			}
		}
		finally
		{
			_row = null;
		}
	}

	public void Label(string text) => Add(OnlineUiElementModel.Label(text ?? string.Empty));

	public void Button(string id, string text, Action clicked)
	{
		var key = Key(id, clicked);
		Bind(key, OnlineUiIntentKind.ControlInvoked, _ => clicked());
		Add(OnlineUiElementModel.Button(key, text ?? string.Empty));
	}

	public void TextField(string id, string label, string value, Action<string> edited, int maxLength = 64)
	{
		if (maxLength < 1 || !ValidText(value, maxLength))
		{
			throw new ArgumentException("Expected single-line text within a positive character limit.", nameof(value));
		}

		var key = Key(id, edited);
		Bind(key, OnlineUiIntentKind.ControlEdited, intent =>
		{
			if (ValidText(intent.Text, maxLength))
			{
				edited(intent.Text);
			}
		});
		Add(OnlineUiElementModel.TextField(key, label ?? string.Empty, value, maxLength: maxLength));
	}

	public void Toggle(string id, string label, bool value, Action<bool> changed)
	{
		var key = Key(id, changed);
		Bind(key, OnlineUiIntentKind.ControlToggled, intent => changed(intent.Flag));
		Add(OnlineUiElementModel.Toggle(key, label ?? string.Empty, value));
	}

	public void Dropdown(string id, string label, IReadOnlyList<string> options, int index, Action<int> selected)
	{
		// The mod may reuse and edit its options between frames. An intent belongs to the displayed list.
		string[] snapshot = [.. options];
		if (index < 0 || index >= snapshot.Length || Array.Exists(snapshot, string.IsNullOrWhiteSpace))
		{
			throw new ArgumentException("Expected a valid index and non-empty options.", nameof(options));
		}

		var key = Key(id, selected);
		Bind(key, OnlineUiIntentKind.ControlSelected, intent =>
		{
			if (intent.Index >= 0 && intent.Index < snapshot.Length)
			{
				selected(intent.Index);
			}
		});
		Add(OnlineUiElementModel.Dropdown(key, label ?? string.Empty, snapshot, index, width: 256f));
	}

	public void Slider(string id, string label, float value, float minimum, float maximum, Action<float> changed)
	{
		if (!float.IsFinite(maximum - minimum) || minimum >= maximum || !float.IsFinite(value) || value < minimum || value > maximum)
		{
			throw new ArgumentException("Expected a finite slider value in an increasing finite range.", nameof(value));
		}

		var key = Key(id, changed);
		Bind(key, OnlineUiIntentKind.ControlChanged, intent =>
		{
			if (intent.Number >= minimum && intent.Number <= maximum)
			{
				changed(intent.Number);
			}
		});

		var text = value.ToString("R", CultureInfo.InvariantCulture);
		if (_row is not null)
		{
			Add(OnlineUiElementModel.Slider(key, label ?? string.Empty, value, minimum, maximum, text));
			return;
		}

		var field = key + ".field";
		Bind(field, OnlineUiIntentKind.ControlCommitted, intent =>
		{
			if (OnlineUiNumberField.Parse(intent.Text, minimum, maximum) is { } number)
			{
				changed(number);
			}
		});
		Rows.Add(OnlineUiElementModel.Paired(label ?? string.Empty,
			OnlineUiElementModel.Slider(key, "", value, minimum, maximum, text),
			OnlineUiElementModel.NumberField(field, text, value, minimum, maximum)));
	}

	private static bool ValidText(string text, int limit) =>
		text is not null && text.Length <= limit && !text.Contains('\r') && !text.Contains('\n');

	private void CheckDrawing()
	{
		if (!_drawing)
		{
			throw new InvalidOperationException("A mod layout is valid only during its draw callback.");
		}
	}

	private string Key(string id, Delegate callback)
	{
		CheckDrawing();
		if (string.IsNullOrWhiteSpace(id) || callback is null)
		{
			throw new ArgumentException("Expected a UI control id and a callback.");
		}

		// Length framing keeps a user-supplied 'speed.field' distinct from the numeric field of 'speed'.
		return $"{prefix}{id.Length}:{id}";
	}

	private void Bind(string key, OnlineUiIntentKind kind, Action<OnlineUiIntent> handler) =>
		Actions.Add(key, intent =>
		{
			if (intent.Kind == kind && intent.ControlId == key)
			{
				invoke(handler, intent);
			}
		});

	private void Add(OnlineUiElementModel element)
	{
		CheckDrawing();
		if (_row is null)
		{
			Rows.Add(OnlineUiRowModel.Of(element));
		}
		else
		{
			_row.Add(element);
		}
	}
}
