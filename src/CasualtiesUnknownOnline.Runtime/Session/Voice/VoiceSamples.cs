using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

internal static class VoiceSamples
{
	// One 20 ms device block, with a possibly shorter final read. Never send the tail after release.
	internal static void Mono(float[] input, int channels, int frames, float[] mono)
	{
		var stride = input.Length / channels;
		for (var i = 0; i < mono.Length; i++)
		{
			var index = i * stride / mono.Length;
			if (index >= frames)
			{
				Array.Clear(mono, i, mono.Length - i);
				break;
			}
			var sum = 0f;
			for (var channel = 0; channel < channels; channel++)
			{
				sum += input[index * channels + channel];
			}
			mono[i] = Math.Clamp(sum / channels, -1f, 1f);
		}
	}
}
