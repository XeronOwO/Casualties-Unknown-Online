using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Distance from the live edge in measured, wrapped rows. A full buffer rolls without changing count.</summary>
public sealed class ConsoleScrollback
{
	private ConsoleLine? _last;
	private float _range;

	public float Offset { get; private set; }

	public int Unread { get; private set; }

	/// <summary>Count arrivals on an inactive tab without advancing its reading position.</summary>
	public int Pending(IReadOnlyList<ConsoleLine> lines)
	{
		for (var i = lines.Count - 1; i >= 0; i--)
		{
			if (ReferenceEquals(lines[i], _last))
			{
				return Math.Min(lines.Count, Unread + lines.Count - 1 - i);
			}
		}

		return lines.Count;
	}

	public void Measure(IReadOnlyList<ConsoleLine> lines, IReadOnlyList<float> heights, float visibleHeight)
	{
		var added = 0;
		var extra = 0f;
		var total = 0f;
		for (var i = 0; i < lines.Count; i++)
		{
			total += heights[i];
			if (ReferenceEquals(_last, lines[i]))
			{
				added = 0;
				extra = 0f;
			}
			else
			{
				added++;
				extra += heights[i];
			}
		}

		_range = Math.Max(0, total - visibleHeight);
		_last = lines.Count > 0 ? lines[lines.Count - 1] : null;
		if (Offset > 0 && added < lines.Count)
		{
			Unread = Math.Min(lines.Count, Unread + added);
			Scroll(extra);
		}
		else
		{
			Follow();
		}
	}

	public void Scroll(float delta)
	{
		Offset = Math.Min(_range, Math.Max(0, Offset + delta));
		if (Offset == 0)
		{
			Unread = 0;
		}
	}

	public void Follow() => Scroll(-Offset);
}
