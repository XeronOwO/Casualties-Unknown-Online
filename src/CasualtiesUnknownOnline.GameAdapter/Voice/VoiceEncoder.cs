extern alias CodecMemory;

using System;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using Concentus;
using Concentus.Enums;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class VoiceEncoder : IDisposable
{
	private readonly IOpusEncoder _encoder = OpusCodecFactory.CreateEncoder(VoicePlayout.Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP);
	private readonly byte[] _buffer = new byte[VoiceChannel.MaxBytes];

	internal VoiceEncoder()
	{
		_encoder.Bitrate = 24000;
		_encoder.Complexity = 4;
	}

	internal void Reset() => _encoder.ResetState();

	internal byte[] Encode(float[] input)
	{
		var count = _encoder.Encode(new CodecMemory::System.ReadOnlySpan<float>(input), VoicePlayout.Samples,
			new CodecMemory::System.Span<byte>(_buffer), _buffer.Length);
		if (count <= 0)
		{
			throw new InvalidOperationException("Invalid speech packet.");
		}
		var packet = new byte[count];
		Array.Copy(_buffer, packet, count);
		return packet;
	}

	public void Dispose() => _encoder.Dispose();
}
