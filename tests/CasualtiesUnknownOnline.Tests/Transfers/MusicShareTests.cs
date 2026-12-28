using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Music;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Transfers;

public sealed class MusicShareTests
{
	[Theory]
	[InlineData(32000, 1)]
	[InlineData(44100, 2)]
	[InlineData(48000, 2)]
	public async Task StreamingKeepsTheOpeningPageBoundariesAndTailInTheCorrectChannel(int rate, int channels)
	{
		using var encoder = new MusicEncoder(rate, channels, rate * 3);
		var track = encoder.Track;
		Assert.Equal(3 * MusicTrack.Rate, track.Samples);
		Assert.InRange(track.Skip, 1, MusicTrack.Rate / 10);
		var buffer = new MusicBuffer(track);
		var noise = new Random(200712);
		for (var page = 0; page < track.Pages; page++)
		{
			var input = new float[channels * rate];
			// Short bursts of diagnostic noise at both ends of each second. Alternate stereo channels.
			if (page < 3)
			{
				for (var sample = 0; sample < rate / 20; sample++)
				{
					input[sample * channels + page % channels] = noise.NextSingle() - 0.5f;
					input[(rate - 1 - sample) * channels + page % channels] = noise.NextSingle() - 0.5f;
				}
			}
			var compressed = encoder.Encode(input);
			Assert.Equal(track.PageBytes, compressed.Length);
			buffer.Accept(MusicWire.Slice("test", page, compressed));
		}
		Assert.Equal(track.Pages, buffer.Count);
		var ring = new float[MusicPcm.Capacity * channels];
		bool Write(float[] data, int offset)
		{
			Assert.Equal(MusicTrack.Rate * channels, data.Length);
			data.CopyTo(ring, offset * channels);
			return true;
		}

		// Run the codec on one worker independent of the shared pool. The deadline
		// covers the whole stream, including a decoder that never returns.
		await Task.Factory.StartNew(() => DecodeStream(buffer, Write), CancellationToken.None,
			TaskCreationOptions.LongRunning, TaskScheduler.Default).WaitAsync(TimeSpan.FromSeconds(10));
		const int window = MusicTrack.Rate / 250;
		double Energy(int start, int channel) => Enumerable.Range(start, window)
			.Average(i => Math.Abs(ring[i * channels + channel]));
		for (var page = 0; page < 3; page++)
		{
			var start = page * MusicTrack.Rate;
			var channel = page % channels;
			Assert.True(Energy(start, channel) > 0.02);
			Assert.True(Energy(start + MusicTrack.Rate - window, channel) > 0.02);
			Assert.True(Energy(start + MusicTrack.Rate / 2, channel) < 0.01);
			if (channels == 2)
			{
				Assert.True(Energy(start + window, channel) > Energy(start + window, 1 - channel) * 2);
			}
		}
	}

	private static void DecodeStream(MusicBuffer buffer, Func<float[], int, bool> write)
	{
		Task<float[]>? pending = null;
		Task<float[]> Schedule(Func<float[]> decode)
		{
			Assert.Null(pending);
			return pending = new Task<float[]>(decode);
		}

		// All pages fit in the lookahead window. Advance the real decoder one
		// page at a time, with a frame before and after each completion.
		using var pcm = new MusicPcm(buffer.Track, Schedule);
		pcm.Pump(buffer, 0, write);
		for (var page = 0; page < buffer.Track.Pages; page++)
		{
			var work = pending;
			Assert.NotNull(work);
			var before = pcm.BufferedUntil;
			pcm.Pump(buffer, 0, write);
			Assert.Equal(before, pcm.BufferedUntil);
			work.RunSynchronously(TaskScheduler.Default);
			pending = null;
			pcm.Pump(buffer, 0, write);
			Assert.True(pcm.BufferedUntil > before);
		}
		Assert.Null(pending);
		Assert.Equal(buffer.Track.Duration, pcm.BufferedUntil);
		Assert.Equal(0, pcm.FirstWrite);
	}

	private readonly Dictionary<ulong, MusicRoom> _rooms = [];
	private readonly List<(ulong From, ulong To, double Due, ModValue Message)> _packets = [];
	private readonly HashSet<string> _dropOnce = [];
	private readonly HashSet<ulong> _blackout = [];
	private readonly HashSet<ulong> _loading = [];
	private readonly List<int> _requested = [];
	private double _now;
	private int _frame;

	private MusicRoom Add(ulong id)
	{
		var room = new MusicRoom(id == 0, () => _now + id * 12345d, (target, frame) =>
		{
			if (_blackout.Contains(target) || _dropOnce.Remove(MusicWire.Text(frame, "kind")))
			{
				return;
			}
			if (id == 1 && MusicWire.Text(frame, "kind") == MusicWire.Status)
			{
				_requested.Add((int)MusicWire.Number(frame, "want"));
			}
			_packets.Add((id, target, _now + 0.06 + (_frame++ % 5) * 0.04, frame));
		}, (_, _) => new Output(() => _now, false), (peer, device) => device == peer + 10, () => !_loading.Contains(id));
		_rooms[id] = room;
		if (id != 0)
		{
			_rooms[0].Join(id);
		}
		return room;
	}

	private Output Select(ulong id, int seconds = 180, ulong? device = null)
	{
		var output = new Output(() => _now, true);
		Assert.True(_rooms[id].Play(device ?? id + 10, output, new MusicTrack(MusicTrack.Rate * seconds, 1, 312)));
		return output;
	}

	private Output Listen(ulong id, ulong device = 10) => (Output)_rooms[id].Devices[device].Output;

	private void Advance(double seconds)
	{
		for (var end = _now + seconds; _now < end; _now += 0.025)
		{
			foreach (var entry in _packets.Where(p => p.Due <= _now).ToArray())
			{
				_packets.Remove(entry);
				if (_rooms.TryGetValue(entry.To, out var room))
				{
					room.Receive(entry.From, entry.Message);
				}
			}
			foreach (var room in _rooms.Values)
			{
				room.Tick();
			}
		}
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public void LossAndJitterStartAllThreeAtZeroBeforeTheFileIsComplete(int owner)
	{
		Add(0);
		Add(1);
		Add(2);
		_dropOnce.UnionWith([MusicWire.Offer, MusicWire.Status, MusicWire.Chunk, MusicWire.Sync]);
		Select((ulong)owner);
		Advance(8);
		var device = (ulong)owner + 10;
		foreach (var room in _rooms.Values)
		{
			var song = room.Devices[device];
			Assert.True(song.Playing);
			Assert.Equal(0, song.FirstOffset);
			Assert.True(song.CachedAtStart < song.Pages);
			Assert.Equal(1, ((Output)song.Output).Starts);
			Assert.Equal(0, song.Stalls);
		}
		var origins = _rooms.Keys.Select(id => Listen(id, device).FirstOrigin).ToArray();
		Assert.InRange(origins.Max() - origins.Min(), 0d, 0.16d);
	}

	[Fact]
	public void AudioRingRetainsTheRealPlaybackPositionAcrossWrapsAndSeeks()
	{
		foreach (var samples in new[] { 0, 312, MusicPcm.Capacity - 1, MusicPcm.Capacity, 210 * MusicTrack.Rate + 39 })
		{
			var seconds = samples / (double)MusicTrack.Rate;
			Assert.Equal(seconds, MusicPcm.Position(MusicPcm.Offset(samples), seconds + 0.12), 6);
		}
	}

	[Fact]
	public void ShortGapUsesBufferLongGapResumesAtMovingPlayhead()
	{
		Add(0);
		Add(1);
		Add(2);
		var host = Select(0, 300);
		Advance(5);
		var song = _rooms[1].Devices[10];
		var listener = Listen(1);
		Assert.True(listener.BufferedUntil > host.Position + 2);
		_blackout.Add(1);
		Advance(2);
		Assert.True(song.Playing);
		Advance(listener.BufferedUntil - host.Position + 4);
		Assert.False(song.Playing);
		Assert.Equal(1, song.Stalls);
		Assert.True(_rooms[2].Devices[10].Playing);
		_requested.Clear();
		var live = host.Position;
		_blackout.Clear();
		Advance(5);
		Assert.True(_requested.First() >= (int)live - 1);
		Assert.Equal(2, listener.Starts);
		Assert.Equal(1, host.Starts);
		Assert.InRange(Math.Abs(listener.Position - host.Position), 0d, 0.16d);
	}

	[Fact]
	public void AbsentOrStalledPeerCannotHoldTheRoomAndLateJoinDoesNotRestartIt()
	{
		var host = Add(0);
		Add(1);
		host.Join(2);
		var original = Select(0);
		Advance(6);
		Assert.True(host.Devices[10].Playing);
		host.Leave(2);
		Add(2);
		Advance(4);
		Assert.True(Listen(2).LastOffset > 1);
		Assert.InRange(Math.Abs(Listen(2).Position - original.Position), 0, 0.16);
		Assert.Equal(1, original.Starts);
	}

	[Fact]
	public void JoiningBeforeTheSceneLoadsDoesNotCreateALostMenuSource()
	{
		Add(0);
		var original = Select(0);
		Advance(4);
		_loading.Add(1);
		var guest = Add(1);
		Advance(15);
		Assert.Empty(guest.Devices);
		_loading.Clear();
		Advance(4);
		var listener = Listen(1);
		Assert.True(listener.LastOffset > 18);
		Assert.InRange(Math.Abs(listener.Position - original.Position), 0, 0.16);
		Assert.Equal(1, listener.Starts);
	}

	[Fact]
	public void GuestCanRejoinACachedSongAndRepairDrift()
	{
		var host = Add(0);
		Add(1);
		Select(1, 40);
		Advance(16);
		Assert.Equal(host.Devices[11].Pages, host.Devices[11].Cached);
		host.Leave(1);
		_rooms.Remove(1);
		Advance(2);
		Add(1);
		Advance(5);
		var returning = Listen(1, 11);
		Assert.True(returning.LastOffset > 10);
		returning.Correct(returning.Position - 1);
		Advance(2);
		Assert.InRange(Math.Abs(returning.Position - Listen(0, 11).Position), 0, 0.16);
		Assert.Equal(1, returning.Starts);
	}

	[Fact]
	public void ASecondSelectionGetsBandwidthBeforeTheFirstDownloadCompletes()
	{
		Add(0);
		Add(1);
		Select(0);
		Advance(3);
		Select(0, device: 13);
		Advance(5);
		foreach (var device in new ulong[] { 10, 13 })
		{
			var player = _rooms[1].Devices[device];
			Assert.True(player.Playing);
			Assert.Equal(0, player.FirstOffset);
			Assert.Equal(0, player.Stalls);
			Assert.True(player.Cached < player.Pages);
		}
	}

	[Fact]
	public void IndependentPlayersAndReplacementIgnoreRetiredSongsAndForeignControl()
	{
		var host = Add(0);
		Add(1);
		var first = Select(0);
		Select(1);
		Advance(6);
		var previous = host.Devices[10].Id;
		var other = host.Devices[11].Id;
		var stale = MusicWire.Announce(10, previous, new MusicTrack(480000, 2, 0));
		Select(0);
		Advance(2);
		host.Receive(1, MusicWire.Signal(MusicWire.Stop, host.Devices[10].Id));
		_rooms[1].Receive(0, stale);
		host.Receive(1, MusicWire.Announce(10, Guid.NewGuid().ToString("N"), new MusicTrack(48000, 2, 0)));
		Advance(5);
		Assert.True(first.Cleared);
		Assert.NotEqual(previous, host.Devices[10].Id);
		Assert.Equal(host.Devices[10].Id, _rooms[1].Devices[10].Id);
		Assert.Equal(other, _rooms[1].Devices[11].Id);
		Assert.All(host.Devices.Values, song => Assert.True(song.Playing));
		Assert.All(_rooms[1].Devices.Values, song => Assert.True(song.Playing));
	}

	[Fact]
	public void CorruptionAndInvalidTrackBoundsAreRejectedBeforeDecode()
	{
		var id = Guid.NewGuid().ToString("N");
		var track = new MusicTrack(48000, 1, 0);
		var data = new byte[track.PageBytes];
		var buffer = new MusicBuffer(track);
		buffer.Accept(MusicWire.Slice(id, 0, [1]));
		buffer.Accept(MusicWire.Slice(id, 4, data));
		buffer.Accept(ModValue.Map(("index", ModValue.Integer(0)), ("data", ModValue.Binary(data)), ("digest", ModValue.Text("bad"))));
		Assert.Equal(0, buffer.Count);
		buffer.Accept(MusicWire.Slice(id, 0, data));
		Assert.Equal(1, buffer.Count);
		Assert.Null(MusicWire.ReadOffer(MusicWire.Announce(10, id, new MusicTrack(int.MaxValue, 1, 0))));
		Assert.Null(MusicWire.ReadOffer(MusicWire.Announce(10, id, new MusicTrack(1, 2, 0, "../file"))));
		Assert.Null(MusicWire.ReadOffer(MusicWire.Announce(10, id, new MusicTrack(1, 10, 0))));
	}

	[Fact]
	public void CancellingBeforePlaybackAndNaturalEndReleaseTheCache()
	{
		var host = Add(0);
		var original = Select(0);
		host.Clear();
		Advance(1);
		Assert.True(original.Cleared);
		Assert.Equal(0, original.Starts);
		var next = Select(0, 2);
		Advance(3);
		Assert.True(next.Cleared);
		Assert.Empty(host.Devices);
	}

	private sealed class Output(Func<double> now, bool owner) : IMusicOutput
	{
		private double _origin;
		internal bool Cleared { get; private set; }
		internal double FirstOrigin { get; private set; }
		internal int Starts { get; private set; }
		internal double LastOffset { get; private set; }
		public bool Failed => false;
		public double Position => now() - _origin;
		public double BufferedUntil { get; private set; }
		public void Correct(double position) => _origin = now() - position;
		public void Clear() => Cleared = true;
		public void Pause()
		{
		}

		public void Tick(MusicBuffer buffer, double position)
		{
			var track = buffer.Track;
			if (owner && buffer.Count < track.Pages)
			{
				buffer.Add(buffer.Count, new byte[track.PageBytes]);
			}
			var end = buffer.Need(track.PageAt(position));
			BufferedUntil = owner || end == track.Pages ? track.Duration : end - track.Skip / (double)MusicTrack.Rate;
		}

		public void Schedule(double offset, double delay)
		{
			_origin = now() + delay - offset;
			LastOffset = offset;
			if (Starts++ == 0)
			{
				FirstOrigin = _origin;
			}
		}
	}
}
