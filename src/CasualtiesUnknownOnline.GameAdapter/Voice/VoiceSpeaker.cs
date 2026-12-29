using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class VoiceSpeaker : IDisposable
{
	private readonly VoicePlayout _playout = new();
	private readonly VoiceDecoder _decoder = new();
	private readonly VoicePcm _pcm = new();
	private readonly VoiceOutput _output;
	private long _nextProbe;
	private bool _measured;
	internal long LastPacket { get; private set; }
	internal int Decoded { get; private set; }
	internal int Concealed { get; private set; }
	internal VoiceAcoustics Mix { get; private set; } = VoiceAcoustics.Lobby;

	internal VoiceSpeaker()
	{
		var go = new GameObject("CUO room voice");
		Object.DontDestroyOnLoad(go);
		var source = go.AddComponent<AudioSource>();
		source.spatialBlend = 0;
		source.dopplerLevel = 0;
		source.bypassReverbZones = true;
		source.ignoreListenerPause = true;
		source.priority = 32;
		source.loop = true;
		_output = go.AddComponent<VoiceOutput>();
		_output.Pcm = _pcm;
		source.Play();
	}

	internal void Push(VoiceFrameMsg frame, long now)
	{
		LastPacket = now;
		_playout.Push(frame, now);
	}

	internal void Tick(VoiceEnvironment environment, ulong id, float level, long now)
	{
		if (!_measured || now >= _nextProbe)
		{
			Mix = environment.Sample(id);
			_nextProbe = now + 80;
			_measured = true;
		}
		_pcm.SetMix(Mix, level, AudioSettings.outputSampleRate);
		while (_playout.TryTake(now, out var packet, out var reset))
		{
			_pcm.Queue(_decoder.Decode(packet, reset), reset);
			Decoded++;
			if (packet.Length == 0)
			{
				Concealed++;
			}
		}
	}

	public void Dispose()
	{
		if (_output != null)
		{
			_output.Pcm = null;
			Object.Destroy(_output.gameObject);
		}
		_decoder.Dispose();
	}
}
