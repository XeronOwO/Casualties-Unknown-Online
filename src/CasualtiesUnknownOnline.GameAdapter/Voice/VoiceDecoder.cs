extern alias CodecMemory;

using System;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using Concentus;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class VoiceDecoder : IDisposable
{
	private readonly IOpusDecoder _decoder = OpusCodecFactory.CreateDecoder(VoicePlayout.Rate, 1);
	private readonly float[] _samples = new float[VoicePlayout.Samples];

	internal float[] Decode(byte[] packet, bool reset)
	{
		if (reset)
		{
			_decoder.ResetState();
		}
		var length = _decoder.Decode(new CodecMemory::System.ReadOnlySpan<byte>(packet),
			new CodecMemory::System.Span<float>(_samples), _samples.Length, false);
		if (length != _samples.Length)
		{
			throw new InvalidOperationException("Invalid speech frame duration.");
		}
		return _samples;
	}

	public void Dispose() => _decoder.Dispose();
}
