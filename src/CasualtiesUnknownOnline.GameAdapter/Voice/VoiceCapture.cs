using System;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

/// <summary>Own the default device only between deliberate press and release edges.</summary>
internal sealed class VoiceCapture : IDisposable
{
	private AudioClip? _clip;
	private VoiceEncoder? _encoder;
	private float[] _input = [];
	private readonly float[] _mono = new float[VoicePlayout.Samples];
	private int _read;
	private int _last;
	private long _changed;
	private int _stride;
	internal bool Live => _clip != null;
	internal int Sent { get; private set; }

	internal void Start(VoiceChannel channel, long now)
	{
		_clip = Open();
		if (_clip == null || _clip.channels < 1 || _clip.frequency < 8000)
		{
			throw new InvalidOperationException("No audio input.");
		}
		_stride = _clip.frequency / 50;
		_input = new float[_stride * _clip.channels];
		_read = _last = Sent = 0;
		_changed = now;
		_encoder ??= new VoiceEncoder();
		_encoder.Reset();
		channel.Begin();
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static AudioClip? Open()
	{
		if (Microphone.devices.Length == 0 || Microphone.IsRecording(null))
		{
			return null;
		}
		return Microphone.Start(null, true, 1, VoicePlayout.Rate);
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static int Position() => Microphone.GetPosition(null);

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void CloseDevice() => Microphone.End(null);

	internal void Pump(VoiceChannel channel, long now, bool ending)
	{
		var clip = _clip!;
		var position = Position();
		if (position < 0 || (position == _last && now - _changed > 1200))
		{
			throw new InvalidOperationException("Audio input stopped advancing.");
		}
		if (position != _last)
		{
			_changed = now;
			_last = position;
		}

		var available = (position - _read + clip.samples) % clip.samples;
		// A long game frame must not leave a second of old speech waiting to be sent.
		if (available > 5 * _stride)
		{
			available = 5 * _stride;
			_read = (position - available + clip.samples) % clip.samples;
		}
		while (available >= _stride || (ending && available > 0))
		{
			if (!clip.GetData(_input, _read))
			{
				throw new InvalidOperationException("Cannot read audio input.");
			}
			var count = Math.Min(available, _stride);
			VoiceSamples.Mono(_input, clip.channels, count, _mono);
			channel.Send(_encoder!.Encode(_mono));
			Sent++;
			_read = (_read + count) % clip.samples;
			available -= count;
		}
		if (ending && Sent != 0)
		{
			// Flush the Opus lookahead without capturing anything beyond release.
			Array.Clear(_mono, 0, _mono.Length);
			channel.Send(_encoder!.Encode(_mono));
			Sent++;
		}
	}

	internal void Stop()
	{
		var clip = _clip;
		_clip = null;
		if (ReferenceEquals(clip, null))
		{
			return;
		}
		try
		{
			CloseDevice();
		}
		finally
		{
			Object.Destroy(clip);
			Array.Clear(_input, 0, _input.Length);
			Array.Clear(_mono, 0, _mono.Length);
			_encoder?.Reset();
		}
	}

	public void Dispose()
	{
		Stop();
		_encoder?.Dispose();
		_encoder = null;
	}
}
