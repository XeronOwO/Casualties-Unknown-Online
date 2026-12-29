using System;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Voice;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class VoicePlaybackTests
{
	private static VoiceFrameMsg Packet(uint id, ulong burst = 1) =>
		new() { Number = id, Stream = burst, Audio = [(byte)id] };

	[Fact]
	public void ReordersEarlyPacketsConcealsOnlyMissingAudioAndDropsTheBacklog()
	{
		var queue = new VoicePlayout();
		queue.Push(Packet(1), 0);
		queue.Push(Packet(0), 10);
		queue.Push(Packet(3), 25);
		Assert.False(queue.TryTake(30, out _, out _));
		Assert.True(queue.TryTake(41, out var first, out var reset) && reset);
		Assert.Equal(0, first[0]);
		Assert.True(queue.TryTake(60, out var second, out reset) && !reset);
		Assert.Equal(1, second[0]);
		Assert.True(queue.TryTake(80, out var gap, out _));
		Assert.Empty(gap);
		queue.Push(Packet(2), 83);
		Assert.True(queue.TryTake(100, out var fourth, out _));
		Assert.Equal(3, fourth[0]);
		Assert.False(queue.TryTake(180, out _, out _));
		queue.Push(Packet(56), 900);
		Assert.False(queue.TryTake(910, out _, out _));
		Assert.True(queue.TryTake(940, out _, out reset) && reset);
		queue.Push(Packet(57), 955);
		queue.Push(Packet(0, 2), 960);
		queue.Push(Packet(58), 980);
		Assert.True(queue.TryTake(1000, out var next, out reset) && reset);
		Assert.Equal(0, next[0]);
		Assert.False(queue.TryTake(1200, out _, out _));
	}

	[Fact]
	public void DeviceBlocksAreDownmixedAndOnlyRecordedSamplesSurviveRelease()
	{
		var result = new float[VoicePlayout.Samples];
		Array.Fill(result, 1);
		var stereo = new float[result.Length * 4];
		for (var i = 0; i < stereo.Length; i += 2)
		{
			stereo[i] = 0.8f;
			stereo[i + 1] = 0.2f;
		}
		VoiceSamples.Mono(stereo, 2, 440, result);
		Assert.All(result.Take(220), value => Assert.Equal(0.5f, value));
		Assert.All(result.Skip(220), value => Assert.Equal(0f, value));
	}

	[Fact]
	public void OpusSpeechRoundTripsResetsAndConcealsOneLoss()
	{
		using var encoder = new VoiceEncoder();
		using var decoder = new VoiceDecoder();
		var tone = Tone(560);
		var packet = encoder.Encode(tone);
		Assert.InRange(packet.Length, 2, VoiceChannel.MaxBytes);
		Assert.True(decoder.Decode(packet, true).Max() > 0.05f);
		Assert.All(decoder.Decode([], false), value => Assert.True(float.IsFinite(value)));
		encoder.Reset();
		Assert.True(decoder.Decode(encoder.Encode(tone), true).Max() > 0.05f);
	}

	private static float[] Tone(int frequency) => Enumerable.Range(0, VoicePlayout.Samples)
		.Select(i => 0.4f * MathF.Sin(2 * MathF.PI * frequency * i / VoicePlayout.Rate)).ToArray();

	private static (float Left, float Right, float Tail) Play(VoiceAcoustics mix, float level = 1)
	{
		var pcm = new VoicePcm();
		pcm.SetMix(mix, level, 48000);
		pcm.Queue(Tone(6200), true);
		var buffer = new float[VoicePlayout.Samples * 4];
		pcm.Render(buffer, 2);
		var left = buffer.Where((_, i) => i % 2 == 0).Sum(Math.Abs);
		var right = buffer.Where((_, i) => i % 2 == 1).Sum(Math.Abs);
		var tail = 0f;
		for (var i = 0; i < 6; i++)
		{
			pcm.Render(buffer, 2);
			tail += buffer.Skip(20).Sum(Math.Abs);
		}
		return (left, right, tail);
	}

	[Fact]
	public void MixerPansAttenuatesAndDampensWallsAndEitherWetHead()
	{
		var lobby = Play(VoiceAcoustics.Lobby);
		Assert.Equal(lobby.Left, lobby.Right);
		Assert.Equal(0f, lobby.Tail);
		Assert.Equal(0f, Play(VoiceAcoustics.Lobby, 0).Left);
		var near = Play(VoiceAcoustics.Cave(3, 0, 0, 1, false, false));
		var far = Play(VoiceAcoustics.Cave(35, 0, 0, 1, false, false));
		var left = Play(VoiceAcoustics.Cave(-3, 0, 0, 1, false, false));
		Assert.True(near.Right > near.Left && left.Left > left.Right);
		Assert.True(far.Right < 0.5f * near.Right);
		Assert.True(Play(VoiceAcoustics.Cave(3, 0, 1, 1, false, false)).Right < near.Right * 0.35f);
		Assert.True(Play(VoiceAcoustics.Cave(3, 0, 0, 1, true, false)).Right < near.Right * 0.35f);
		Assert.True(Play(VoiceAcoustics.Cave(3, 0, 0, 1, false, true)).Right < near.Right * 0.35f);
		Assert.True(Play(VoiceAcoustics.Cave(3, 0, 0, 0.35f, false, false)).Tail > near.Tail + 1);
		Assert.Equal(near.Right * 0.35f, Play(VoiceAcoustics.Cave(3, 0, 0, 1, false, false), 0.35f).Right, 2);
	}
}
