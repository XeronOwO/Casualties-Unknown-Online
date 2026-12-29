using System;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

/// <summary>Unity invokes this source on the audio thread. All scene reads and codec work stay on the main thread.</summary>
internal sealed class VoiceOutput : MonoBehaviour
{
	internal volatile VoicePcm? Pcm;

	private void OnAudioFilterRead(float[] data, int channels)
	{
		if (Pcm is { } pcm)
		{
			pcm.Render(data, channels);
		}
		else
		{
			Array.Clear(data, 0, data.Length);
		}
	}
}
