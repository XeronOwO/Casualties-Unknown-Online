using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;
using CasualtiesUnknownOnline.Music;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Transfers;

public sealed class MusicShareTests
{
	private readonly Dictionary<ulong, MusicShareService> _rooms = [];
	private readonly Dictionary<ulong, Output> _devices = [];
	private readonly List<(ulong From, ulong To, double Due, ModValue Message)> _packets = [];
	private readonly HashSet<string> _dropOnce = [];
	private double _now;
	private int _frame;

	private MusicShareService Add(ulong id)
	{
		var output = new Output(() => _now);
		_devices[id] = output;
		var room = new MusicShareService(id == 0, output, () => _now + id * 12345d, (target, frame) =>
		{
			if (_dropOnce.Remove(MusicWire.Text(frame, "kind")))
			{
				return;
			}
			_packets.Add((id, target, _now + 0.06 + (_frame++ % 5) * 0.04, frame));
		});
		_rooms[id] = room;
		if (id != 0)
		{
			_rooms[0].Join(id);
		}
		return room;
	}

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
	[InlineData(0, ".mp3")]
	[InlineData(1, ".ogg")]
	[InlineData(2, ".wav")]
	public void LossAndJitterNeverConsumeTheIntroBeforeEveryoneHasDecoded(int source, string format)
	{
		Add(0);
		Add(1);
		Add(2);
		var bytes = new byte[MusicWire.ChunkSize * 18 + 9];
		bytes[^1] = 95;
		_dropOnce.UnionWith([MusicWire.Offer, MusicWire.Want, MusicWire.Chunk, MusicWire.Ready, MusicWire.Start]);
		_devices[2].Decoding = true;
		Assert.True(_rooms[(ulong)source].Share(format, bytes));
		Advance(13);
		Assert.All(_devices.Values, d => Assert.Null(d.Origin));
		_devices[2].Decoding = false;
		Advance(6);
		foreach (var player in _devices.Values)
		{
			Assert.Equal(bytes, player.Data);
			Assert.Equal(format, player.Format);
			Assert.InRange(player.Origin!.Value, 14, 16);
			Assert.InRange(player.Offset, 0d, 0.075d);
			Assert.Equal(1, player.Starts);
		}
		Assert.InRange(_devices.Values.Max(d => d.Origin!.Value) - _devices.Values.Min(d => d.Origin!.Value), 0d, 0.15d);
	}

	[Fact]
	public void PlaybackClockRecoversFromALoadingStallWithoutRestartingTheAudio()
	{
		var host = Add(0);
		Add(1);
		host.Share(".mp3", [1, 2, 3]);
		Advance(6);
		_devices[1].Seek(_devices[1].Position - 0.94d);
		Advance(2.5);
		Assert.InRange(Math.Abs(_devices[1].Position - _devices[0].Position), 0d, 0.16d);
		Assert.Equal(1, _devices[1].Starts);
	}

	[Fact]
	public void DisconnectRejoinAndLateJoinUseTheRunningHostClock()
	{
		var host = Add(0);
		var guest = Add(1);
		guest.Share(".mp3", new byte[140000]);
		Advance(0.6);
		Add(2);
		Advance(6);
		Assert.True(host.Playing);
		Assert.True(_rooms[2].Playing);
		_rooms.Remove(2);
		host.Leave(2);
		Advance(2);
		Add(2);
		Add(3);
		Advance(5);
		Assert.All(_devices.Values, d => Assert.InRange(Math.Abs(d.Origin!.Value - _devices[0].Origin!.Value), 0d, 0.16d));
		Assert.True(_devices[3].Offset > 4);
		Assert.Equal(1, _devices[0].Starts);
		guest.Cancel();
		Advance(1);
		Assert.All(_rooms.Values, r => Assert.False(r.Active));
		Assert.All(_devices.Values, d => Assert.Null(d.Data));
	}

	[Fact]
	public void OriginalGuestCanReconnectDuringTheirOwnTrack()
	{
		var host = Add(0);
		var original = Add(1);
		original.Share(".mp3", new byte[90000]);
		Advance(5);
		Assert.True(host.Playing);
		host.Leave(1);
		_rooms.Remove(1);
		Advance(2);
		var returning = Add(1);
		Advance(4);
		Assert.True(returning.Playing);
		Assert.Equal(1, _devices[0].Starts);
		Assert.True(_devices[1].Offset > 3);
	}

	[Fact]
	public void AStalledOrDepartedListenerDoesNotHoldTheRoomForever()
	{
		var host = Add(0);
		Add(1);
		host.Join(2);
		host.Join(3);
		host.Share(".wav", new byte[1000]);
		Advance(3);
		host.Leave(2);
		Assert.False(host.Playing);
		Advance(20);
		Assert.True(host.Playing);
		Assert.True(_rooms[1].Playing);
	}

	[Fact]
	public void ReplacementRejectsOldControlAndAnotherPeeringPlayerCannotCancel()
	{
		var host = Add(0);
		Add(1);
		Add(2);
		host.Share(".mp3", [1, 2, 3]);
		Advance(4);
		var retired = host.CurrentId!;
		host.Share(".ogg", [4, 5]);
		Advance(0.7);
		host.Receive(2, MusicWire.Signal(MusicWire.Stop, host.CurrentId!));
		_rooms[1].Receive(0, MusicWire.Signal(MusicWire.Stop, retired));
		Advance(5);
		Assert.True(host.Playing);
		Assert.Equal(new byte[] { 4, 5 }, _devices[1].Data);
		Assert.Equal(2, _devices[1].Starts);
	}

	[Fact]
	public void ATruncatedOrCorruptTransferNeverReachesPlayback()
	{
		var host = Add(0);
		host.Join(1);
		var file = new BulkFile(Guid.NewGuid().ToString("N"), 3, BulkSender.Hash([1, 2, 3]), MusicWire.ChunkSize);
		host.Receive(1, MusicWire.Announce(file, ".mp3"));
		host.Receive(1, MusicWire.Slice(file, 0, [8, 9, 10]));
		Assert.False(host.Active);
		Assert.Null(_devices[0].Data);
		Assert.False(host.Share(".exe", [1]));
		Assert.False(host.Share(".wav", []));
		Assert.Null(MusicWire.ReadOffer(MusicWire.Announce(new BulkFile(file.Id, MusicWire.MaximumBytes + 1, file.Sha256, file.ChunkBytes), ".mp3")));
		Assert.Null(MusicWire.ReadOffer(MusicWire.Announce(file, "../.mp3")));
	}

	[Fact]
	public void CancellingBeforePlaybackAndNaturalEndReleaseTheCache()
	{
		var host = Add(0);
		host.Share(".wav", [1]);
		Advance(0.2);
		host.Cancel();
		Advance(3);
		Assert.Equal(0, _devices[0].Starts);
		host.Share(".mp3", [2]);
		Advance(3);
		Assert.True(host.Playing);
		_devices[0].Ended = true;
		Advance(0.2);
		Add(1);
		Advance(3);
		Assert.False(host.Active);
		Assert.Null(_devices[1].Data);
	}

	private sealed class Output(Func<double> now) : IMusicOutput
	{
		internal byte[]? Data { get; private set; }
		internal string Format { get; private set; } = "";
		internal double? Origin { get; private set; }
		internal int Starts { get; private set; }
		internal double Offset { get; private set; }
		internal bool Decoding { get; set; }
		public bool Ready => Data != null && !Decoding;
		public bool Failed => false;
		public bool Ended { get; set; }
		public double Duration => 60d;
		public double Position => now() - (Origin ?? now());
		public void Seek(double position) => Origin = now() - position;
		public void Clear() => Data = null;
		public void Notice(string key)
		{
		}

		public void Prepare(string format, byte[] bytes)
		{
			Format = format;
			Data = bytes;
		}

		public bool Play(double offset)
		{
			Origin = now() - offset;
			Offset = offset;
			Starts++;
			return true;
		}
	}
}
