using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

/// <summary>Head-relative attenuation, horizontal direction, low pass and early reflections.</summary>
internal sealed record VoiceAcoustics(float Gain, float Pan, float Cutoff, float Reflections, float Delay)
{
	internal static readonly VoiceAcoustics Lobby = new(1, 0, 12000, 0, 0.03f);

	internal static VoiceAcoustics Cave(float dx, float dy, float cover, float openness,
		bool speakerWet, bool listenerWet)
	{
		var distance = MathF.Sqrt(dx * dx + dy * dy);
		var pan = 0.85f * dx / (distance + 2f);
		var gain = 1f / (1f + MathF.Pow(Math.Max(0, distance - 3) / 15f, 1.65f));
		gain *= 1 - 0.58f * cover;
		var cutoff = 11000f / (1 + 6 * cover + 0.015f * distance);
		if (speakerWet || listenerWet)
		{
			gain *= speakerWet && listenerWet ? 0.8f : 0.68f;
			cutoff = Math.Min(cutoff, speakerWet && listenerWet ? 1100 : 740);
		}

		// A small chamber gives early, dense reflections. An open shaft has a quieter, later return.
		var wet = (1 - openness) * (0.24f + 0.08f * cover);
		return new VoiceAcoustics(gain, pan, cutoff, wet, 0.018f + 0.066f * openness);
	}
}
