extern alias CodecMemory;

using System;
using Concentus;
using Concentus.Enums;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Keep Opus and Speex state across pages. Only the main thread reads the selected Unity clip.</summary>
internal sealed class MusicEncoder : IDisposable
{
	private readonly IOpusEncoder _encoder;
	private readonly IResampler? _resampler;
	private readonly float[]? _converted;
	internal MusicTrack Track { get; }

	internal MusicEncoder(int rate, int channels, int samples)
	{
		if (channels is < 1 or > 2 || rate is < 8000 or > 192000 || samples <= 0
			|| samples / (double)rate > MusicTrack.MaximumPages - 1)
		{
			throw new ArgumentOutOfRangeException(nameof(samples));
		}
		_encoder = OpusCodecFactory.CreateEncoder(MusicTrack.Rate, channels, OpusApplication.OPUS_APPLICATION_AUDIO);
		_encoder.UseVBR = false;
		_encoder.Bitrate = channels == 1 ? 96000 : 160000;
		_encoder.Complexity = 5;
		if (rate != MusicTrack.Rate)
		{
			_resampler = ResamplerFactory.CreateResampler(channels, rate, MusicTrack.Rate, 5);
			_converted = new float[MusicTrack.Rate * channels];
		}
		Track = new MusicTrack((int)Math.Ceiling((double)samples * MusicTrack.Rate / rate), channels,
			_encoder.Lookahead + (_resampler?.OutputLatencySamples ?? 0));
	}

	internal byte[] Encode(float[] input)
	{
		if (_resampler != null && _converted != null)
		{
			var incoming = input.Length / Track.Channels;
			var outgoing = MusicTrack.Rate;
			_resampler.ProcessInterleaved(input, ref incoming, _converted, ref outgoing);
			if (outgoing != MusicTrack.Rate || incoming * Track.Channels != input.Length)
			{
				throw new InvalidOperationException("Incomplete resampling page.");
			}
			input = _converted;
		}
		var data = new byte[Track.PageBytes];
		var stride = MusicTrack.Frame * Track.Channels;
		for (var i = 0; i < MusicTrack.Frames; i++)
		{
			var size = _encoder.Encode(new CodecMemory::System.ReadOnlySpan<float>(input, i * stride, stride), MusicTrack.Frame,
				new CodecMemory::System.Span<byte>(data, i * Track.FrameBytes, Track.FrameBytes), Track.FrameBytes);
			if (size != Track.FrameBytes)
			{
				throw new InvalidOperationException("Unexpected Opus packet size.");
			}
		}
		return data;
	}

	public void Dispose()
	{
		_encoder.Dispose();
		_resampler?.Dispose();
	}
}
