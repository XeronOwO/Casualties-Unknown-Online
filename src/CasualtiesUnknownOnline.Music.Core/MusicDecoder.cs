extern alias CodecMemory;

using System;
using Concentus;

namespace CasualtiesUnknownOnline.Music;

internal sealed class MusicDecoder(MusicTrack track) : IDisposable
{
	private readonly IOpusDecoder _decoder = OpusCodecFactory.CreateDecoder(MusicTrack.Rate, track.Channels);

	internal float[] Decode(byte[] page)
	{
		var output = new float[MusicTrack.Rate * track.Channels];
		var stride = MusicTrack.Frame * track.Channels;
		for (var i = 0; i < MusicTrack.Frames; i++)
		{
			if (_decoder.Decode(new CodecMemory::System.ReadOnlySpan<byte>(page, i * track.FrameBytes, track.FrameBytes),
				new CodecMemory::System.Span<float>(output, i * stride, stride), MusicTrack.Frame, false) != MusicTrack.Frame)
			{
				throw new InvalidOperationException("Invalid Opus frame.");
			}
		}
		return output;
	}

	public void Dispose() => _decoder.Dispose();
}
