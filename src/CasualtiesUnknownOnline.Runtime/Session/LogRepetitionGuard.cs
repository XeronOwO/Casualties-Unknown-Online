using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>
/// Tracks repeated subjects for callers that also report their totals on completion.
/// Callers choose the subject and call TryFlush when the subject ends. Capacity bounds
/// the number of remembered subjects. Item corrections record every event separately.
/// </summary>
internal sealed class LogRepetitionGuard(int suppressAfter, int capacity = 256)
{
	private readonly Dictionary<object, Entry> _entries = [];
	private readonly List<object> _order = [];

	/// <summary>How many reports of one subject are written before the identical ones are refused.</summary>
	internal int SuppressAfter { get; } = suppressAfter >= 1
		? suppressAfter
		: throw new ArgumentOutOfRangeException(nameof(suppressAfter), suppressAfter, "a window of zero would swallow the first line as well");

	/// <summary>How many subjects a window keeps at once (the oldest is dropped past it).</summary>
	internal int Capacity { get; } = capacity >= 1
		? capacity
		: throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "a window of zero could never report anything");

	/// <summary>Subjects currently tracked — a leak probe for the guard's own tests.</summary>
	internal int TrackedKeys => _entries.Count;

	/// <summary>
	/// Every subject this window is still holding, oldest first, as a COPY the caller may iterate while it
	/// flushes (<see cref="TryFlush"/> mutates the set). A run that outlives the thing that reported it — a
	/// failure the session ends before it resolves — is reported by walking this and flushing each subject:
	/// the window's own lines say the fact, and the walk says how many repeats it swallowed, so a bound never
	/// makes a standing repetition's size untold. Bounded by <c>capacity</c>, like the entries it names.
	/// </summary>
	internal IReadOnlyList<object> Subjects => [.. _order];

	/// <summary>
	/// True = write the line now, with <paramref name="repeat"/> as the line's index in the window (0 for
	/// the first, so the log reads as "the third identical line"). False = the subject's window is spent
	/// and the caller must count the line with <see cref="Suppressed"/> instead of writing it.
	/// </summary>
	internal bool TryLog(object key, object? value, out int repeat)
	{
		if (!_entries.TryGetValue(key, out var entry))
		{
			Add(key, value);
			repeat = 0;
			return true;
		}

		entry.Value = value;
		if (entry.Step < SuppressAfter)
		{
			entry.Step++;
			repeat = entry.Step - 1;
			return true;
		}

		entry.Suppressed++;
		repeat = 0;
		return false;
	}

	/// <summary>Lines this subject was refused so far.</summary>
	internal int Suppressed(object key) => _entries.TryGetValue(key, out var entry) ? entry.Suppressed : 0;

	/// <summary>
	/// The subject stopped repeating: forget its window and hand back what it swallowed, so the caller can
	/// write the summary line that completes the story. False when the subject was untracked or cost
	/// nothing — the entry goes either way, because a window is a repetition bound and not a history.
	/// </summary>
	internal bool TryFlush(object key, out int suppressed)
	{
		if (_entries.TryGetValue(key, out var entry))
		{
			suppressed = entry.Suppressed;
			Remove(key);
			return suppressed > 0;
		}

		suppressed = 0;
		return false;
	}

	/// <summary>Forget every window (session end, world teardown, unbind).</summary>
	internal void Clear()
	{
		_entries.Clear();
		_order.Clear();
	}

	private void Add(object key, object? value)
	{
		if (_entries.Count >= Capacity)
		{
			var oldest = _order[0];
			_order.RemoveAt(0);
			_entries.Remove(oldest);
		}

		_entries[key] = new Entry { Value = value, Step = 1 };
		_order.Add(key);
	}

	private void Remove(object key)
	{
		_entries.Remove(key);
		_order.Remove(key);
	}

	private sealed class Entry
	{
		internal object? Value;
		internal int Step;
		internal int Suppressed;
	}
}
