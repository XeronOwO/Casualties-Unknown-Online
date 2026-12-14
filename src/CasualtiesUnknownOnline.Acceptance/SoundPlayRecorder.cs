using System;
using System.Globalization;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>
/// Records the game's own one-shot sounds, so a batch can see a sound that has already finished.
///
/// <para>
/// A one-shot is invisible to a sampler: <c>audio-recent</c> can only answer a clip that happens to be mid-play when it is
/// asked, and an impact that lands between two driver round trips is missed no matter how long the fall is (measured
/// 2026-11-02: a 20-unit fall sampled eight times answered nothing on either client). Both native entry points
/// dispatch through the AudioClip overload, where each call represents one playback.
/// </para>
///
/// <para>
/// It lives in the batch-only assembly and records nothing unless a batch installed it: the ring buffer is bounded, the
/// prefix does no work while <see cref="Enabled"/> is false, and the plugin is not deployed to a production install.
/// </para>
/// </summary>
internal static class SoundPlayRecorder
{
	/// <summary>
	/// 4096 entries, not 256: the newest last and the oldest fall off the front, and a busy batch client
	/// plays thousands of sounds between two driver round trips (measured 2026-11-25: the member's raw
	/// counter passed 37 000 in one run, and the clip a row waited for was pushed out of a 256-entry ring
	/// before the next read).
	/// </summary>
	private const int Capacity = 4096;

	/// <summary>Newest last. A plain list with a cap: 256 entries is small and the oldest fall off the front.</summary>
	private static readonly List<Entry> Entries = [];

	private static readonly object Gate = new();

	/// <summary>Turns recording on. A batch installs it explicitly, like the staged input channel.</summary>
	internal static bool Enabled { get; private set; }

	internal readonly struct Entry(string clip, float time, Vector2 position)
	{
		internal string Clip { get; } = clip;

		internal float Time { get; } = time;

		internal Vector2 Position { get; } = position;
	}

	internal static void Start()
	{
		lock (Gate)
		{
			Entries.Clear();
			Enabled = true;
		}
	}

	internal static void Stop()
	{
		lock (Gate)
		{
			Enabled = false;
		}
	}

	/// <summary>The recorded entries whose clip contains <paramref name="match"/> (ordinal-ignore-case), newest last.</summary>
	internal static List<Entry> Since(string match)
	{
		lock (Gate)
		{
			var matches = new List<Entry>(Entries.Count);
			foreach (var entry in Entries)
			{
				if (match.Length == 0 || entry.Clip.IndexOf(match, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					matches.Add(entry);
				}
			}

			return matches;
		}
	}

	internal static int CountAt(string clip, Vector2 position)
	{
		lock (Gate)
		{
			var count = 0;
			foreach (var entry in Entries)
			{
				if (string.Equals(entry.Clip, clip, StringComparison.Ordinal) && (entry.Position - position).sqrMagnitude < 0.01f)
				{
					count++;
				}
			}

			return count;
		}
	}

	internal static void Clear()
	{
		lock (Gate)
		{
			Entries.Clear();
		}
	}

	/// <summary>
	/// Sound.Play(string, ...) resolves the clip and calls this overload. Counting both doubles every named sound.
	/// </summary>
	internal static void Install(Harmony harmony)
	{
		var byClip = AccessTools.Method(typeof(Sound), nameof(Sound.Play),
			[typeof(AudioClip), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool)]);
		if (byClip == null)
		{
			throw new InvalidOperationException("Sound.Play(AudioClip, ...) is missing on this build.");
		}

		harmony.Patch(byClip, prefix: new HarmonyMethod(typeof(SoundPlayRecorder), nameof(PrefixClip)));
	}

	private static void PrefixClip(AudioClip clip, Vector2 pos)
	{
		RawCalls++;
		Record(clip == null ? "" : clip.name, pos); // Unity object — ==
	}

	/// <summary>Plays one probe sound through the game's own entry and answers how many calls the prefixes have seen since the process started. A managed call compiled in this assembly is a fresh call site, so a zero answer means the patch does not reach the method at all.</summary>
	internal static long ProbePlay()
	{
		Sound.Play("probe", Vector2.zero, false, true, null, 1f, 1f, false, false);
		return RawCalls;
	}

	/// <summary>How many calls the prefixes have seen, armed or not. A zero here means the patch never ran at all, which is a different fault from "the buffer was empty".</summary>
	internal static long RawCalls { get; private set; }

	/// <summary>
	/// One plain-text answer for a batch: <c>raw=&lt;n&gt;|clip@time;clip@time;…</c>, newest last, filtered by
	/// <paramref name="match"/>. The formatting lives here rather than in an eval expression, so a reading cannot fail on
	/// reflection over the entry struct (measured 2026-11-02: the same read threw a NullReferenceException from the eval).
	/// </summary>
	internal static string Read(string match)
	{
		var builder = new StringBuilder("raw=");
		builder.Append(RawCalls.ToString(CultureInfo.InvariantCulture)).Append('|');
		var first = true;
		foreach (var entry in Since(match))
		{
			if (!first)
			{
				builder.Append(';');
			}

			builder.Append(entry.Clip).Append('@').Append(entry.Time.ToString("0.0", CultureInfo.InvariantCulture));
			first = false;
			if (builder.Length > 900)
			{
				break;
			}
		}

		return builder.ToString();
	}

	private static void Record(string clip, Vector2 position)
	{
		if (!Enabled || string.IsNullOrEmpty(clip))
		{
			return;
		}

		lock (Gate)
		{
			Entries.Add(new Entry(clip, Time.time, position));
			if (Entries.Count > Capacity)
			{
				Entries.RemoveRange(0, Entries.Count - Capacity);
			}
		}
	}
}
