using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Reads an incomplete state against its schema. Only the fragment being edited is replaced.</summary>
internal static class SnbtCompletion
{
	// Overlay inherits nested fields; merge inherits only the current compound; replacement inherits nothing.
	internal enum Mode { Overlay, Merge, Replace }

	internal static SnbtCompletionFragment KeyFragment(string text, ItemStateKeyShape key) =>
		new SnbtCompletionFragment(text, key.HintKey ?? key.Shape switch
		{
			ItemStateScalarShape { Kind: ItemStateValueKind.Float or ItemStateValueKind.NonNegativeFloat } => "item.hint.number",
			ItemStateScalarShape { Kind: ItemStateValueKind.Integer } => "item.hint.integer",
			ItemStateScalarShape { Kind: ItemStateValueKind.Bool } => "item.hint.boolean",
			ItemStateScalarShape { Kind: ItemStateValueKind.String } => "item.hint.string",
			ItemStateListShape { Element: ItemStateScalarShape { Kind: ItemStateValueKind.String } } => "item.hint.strings",
			_ => null,
		});

	internal static bool TryFragments(string text, ItemStateShape root, out string prefix, out IReadOnlyList<SnbtCompletionFragment> fragments, Mode mode = Mode.Overlay)
	{
		prefix = "";
		fragments = [];
		if (text.Length == 0 || text[0] is not ('{' or '['))
		{
			fragments = Values(root, text);
			return fragments.Count > 0;
		}

		var frames = new Stack<Frame>();
		var start = 0;
		var quote = '\0';
		for (var i = 0; i < text.Length; i++)
		{
			var c = text[i];
			if (quote != '\0')
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == quote)
				{
					quote = '\0';
				}

				continue;
			}

			if (c is '"' or '\'')
			{
				quote = c;
				continue;
			}

			if (c is not ('{' or '[' or ':' or ',' or '}' or ']'))
			{
				continue;
			}

			var segment = text.Substring(start, i - start).Trim();
			start = i + 1;
			var frame = frames.Count == 0 ? null : frames.Peek();
			if (c is '{' or '[')
			{
				var expected = frame is null ? root : frame.Expected;
				if (segment.Length > 0 || frame?.Closed == true || frames.Count > SnbtParser.MaxDepth
					|| (c == '{' ? expected is not ItemStateCompoundShape : expected is not ItemStateListShape))
				{
					return false;
				}

				var requireAll = frame is null ? mode == Mode.Replace : mode == Mode.Merge || frame.RequireAll || frame.IsList;
				frames.Push(new Frame(expected!, requireAll));
				continue;
			}

			if (frame is null)
			{
				return false;
			}

			if (c == ':')
			{
				if (!frame.TryKey(segment))
				{
					return false;
				}
			}
			else if (c == ',')
			{
				if (!frame.Complete(segment))
				{
					return false;
				}

				frame.Next();
			}
			else
			{
				if (frame.End != c.ToString() || !frame.CanClose || !(frame.Empty(segment) || frame.Complete(segment)))
				{
					return false;
				}

				frames.Pop();
				if (frames.Count == 0)
				{
					return false;
				}

				frames.Peek().Closed = true;
			}
		}

		while (start < text.Length && char.IsWhiteSpace(text[start]))
		{
			start++;
		}

		var active = frames.Peek();
		var tail = text.Substring(start);
		if (quote == '\0' && active.Complete(tail.TrimEnd()))
		{
			prefix = text;
			fragments = active.AfterValue();
		}
		else if (!active.Closed)
		{
			prefix = text.Substring(0, start);
			fragments = active.Expected is { } shape ? Values(shape, tail) : active.Keys(Partial(tail), "");
			if (active.Empty(tail) && active.CanClose)
			{
				fragments = [.. fragments, new(active.End, null)];
			}
		}

		return true;
	}

	private static IReadOnlyList<SnbtCompletionFragment> Values(ItemStateShape shape, string text)
	{
		var partial = Partial(text);
		return shape switch
		{
			ItemStateCompoundShape when text.Length == 0 => [new("{", null)],
			ItemStateListShape when text.Length == 0 => [new("[", null)],
			ItemStateScalarShape { Kind: ItemStateValueKind.Bool } =>
				[.. new[] { "true", "false" }.Where(s => s.StartsWith(text, StringComparison.OrdinalIgnoreCase) && s != text)
					.Select(s => new SnbtCompletionFragment(s, null))],
			ItemStateScalarShape { Kind: ItemStateValueKind.String, Choices: { } choices } =>
				[.. choices.Where(s => s.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
					.Select(s => new SnbtCompletionFragment(SnbtWriter.Write(new SnbtString(s)), null))
					.Where(fragment => fragment.Text != text)],
			_ => [],
		};
	}

	private static string Partial(string text)
	{
		if (text.Length == 0 || text[0] is not ('"' or '\''))
		{
			return text;
		}

		var index = 0;
		return SnbtText.TryReadQuoted(text, ref index, out var value, out _) && index == text.Length ? value : text.Substring(1);
	}

	private sealed class Frame(ItemStateShape shape, bool requireAll)
	{
		private readonly ItemStateCompoundShape? _compound = shape as ItemStateCompoundShape;
		private readonly ItemStateShape? _element = (shape as ItemStateListShape)?.Element;
		private readonly HashSet<string> _seen = [with(StringComparer.Ordinal)];
		private ItemStateShape? _pending;

		internal bool RequireAll { get; } = requireAll;
		internal bool IsList => _element is not null;
		internal string End => IsList ? "]" : "}";
		internal bool CanClose => !RequireAll || _compound is null || _seen.Count == _compound.Keys.Count;
		internal ItemStateShape? Expected => _element ?? _pending;
		internal bool Closed { get; set; }

		internal bool TryKey(string segment)
		{
			if (_compound is null || _pending is not null)
			{
				return false;
			}

			var key = Partial(segment);
			_pending = _compound.Keys.FirstOrDefault(candidate => candidate.Name == key)?.Shape;
			return _pending is not null && _seen.Add(key);
		}

		internal bool Empty(string segment) => !Closed && _pending is null && segment.Length == 0;

		internal bool Complete(string segment)
		{
			if (Closed)
			{
				return segment.Length == 0;
			}

			if (segment.Length == 0 || Expected is not ItemStateScalarShape scalar || !SnbtParser.TryParse(segment, out var value, out _))
			{
				return false;
			}

			return scalar.Kind switch
			{
				ItemStateValueKind.Float => ItemStateScalarShape.TryFloat(value, out _),
				ItemStateValueKind.NonNegativeFloat => ItemStateScalarShape.TryFloat(value, out _, nonNegative: true),
				ItemStateValueKind.Integer => ItemStateScalarShape.TryInt32(value, out _),
				ItemStateValueKind.Bool => value is SnbtBool or SnbtInteger { Value: 0 or 1 },
				ItemStateValueKind.String => value is SnbtString s && (scalar.Choices is null || scalar.Choices.Contains(s.Value)),
				_ => false,
			};
		}

		internal void Next()
		{
			_pending = null;
			Closed = false;
		}

		internal IReadOnlyList<SnbtCompletionFragment> Keys(string partial, string separator)
		{
			var keys = new List<SnbtCompletionFragment>();
			foreach (var key in _compound!.Keys)
			{
				if (!_seen.Contains(key.Name) && key.Name.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
				{
					var name = SnbtWriter.KeyNeedsQuotes(key.Name) ? SnbtWriter.Write(new SnbtString(key.Name)) : key.Name;
					keys.Add(KeyFragment(separator + name + ":", key));
				}
			}

			return keys;
		}

		internal IReadOnlyList<SnbtCompletionFragment> AfterValue()
		{
			var next = IsList ? [new SnbtCompletionFragment(_element is ItemStateCompoundShape ? ",{" : ",", null)] : Keys("", ",");
			return CanClose ? [new(End, null), .. next] : next;
		}
	}
}
