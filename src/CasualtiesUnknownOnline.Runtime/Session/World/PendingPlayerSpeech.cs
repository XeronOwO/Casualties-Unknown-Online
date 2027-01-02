using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>A native Talker has one current line. Keep its original age while the speaker enters view.</summary>
internal sealed class PendingPlayerSpeech
{
	private readonly Dictionary<ulong, Bubble> _pending = [];
	private readonly List<ulong> _finished = [];

	private readonly record struct Bubble(WorldReportGeneration Generation, string Text, long Received);

	internal void Report(ulong speaker, WorldReportGeneration generation, string text, long nowMs) =>
		_pending[speaker] = new(generation, text, nowMs);

	internal void Remove(ulong speaker) => _pending.Remove(speaker);

	internal void Clear() => _pending.Clear();

	internal bool HasPending => _pending.Count != 0;

	internal void Update(WorldReportGeneration? current, long nowMs, Func<ulong, string, float, bool> display)
	{
		_finished.Clear();
		foreach (var (speaker, line) in _pending)
		{
			var elapsed = (nowMs - line.Received) / 1000f;
			// Talker types 18 characters a second, then holds the completed line for three seconds.
			if (line.Generation != current || elapsed < 0f || elapsed >= 3f + line.Text.Length / 18f
				|| display(speaker, line.Text, elapsed))
			{
				_finished.Add(speaker);
			}
		}

		foreach (var speaker in _finished)
		{
			_pending.Remove(speaker);
		}
	}
}
