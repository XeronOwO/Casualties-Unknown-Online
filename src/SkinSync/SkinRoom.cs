using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace SkinSyncMod;

/// <summary>Only current participants own resources. A revision belongs to a wearer, not to an image.</summary>
internal sealed class SkinRoom(Action<ulong, byte[]> send, Func<string, bool> available,
	Action<ulong, string?, SkinSyncSettings?> display, Action<string, byte[]> received)
{
	private const int Chunk = BulkTransferPolicy.DefaultChunkBytes;
	private const int Window = BulkTransferPolicy.DefaultWindow;
	private const int MaxReceiving = 4;
	private const int Wire = 1;
	private enum Kind : byte { Hello, State, Request, Slice }

	private sealed class Peer
	{
		public long Version;
		public string? Hash;
		public int Length;
		public SkinSyncSettings? Options;
		public bool Shown;
		public bool Announce = true;
		public bool Rejected;
		public int Attempts;
		public double Retry;
		public double NextHello;
		public int Greetings;
		public double NextDigest = double.MaxValue;
		public BulkReceiver? Receiver;
		public int Expected;
		public Queue<int> Outbound { get; } = new();
	}

	private readonly Dictionary<ulong, Peer> _peers = [];
	private readonly HashSet<string> _decoding = new(StringComparer.Ordinal);
	private readonly Queue<ulong> _turns = new();
	private string _hash = "";
	private byte[] _bytes = [];
	private byte[] _options = [];
	private long _version = DateTime.UtcNow.Ticks;
	private double _nextFrame;

	internal int Pending => _peers.Values.Count(p => p.Hash != null && !p.Shown && !p.Rejected);
	internal int Rejected => _peers.Values.Count(p => p.Rejected);
	internal bool Uses(string key) => _peers.Values.Any(p => p.Hash == key && !p.Rejected);
	internal int Receivers => _peers.Values.Count(p => p.Receiver != null);

	internal void Publish(byte[] bytes, byte[] options)
	{
		if (bytes.Length > SkinBundle.ByteLimit || options.Length > SkinOptionsCodec.Limit)
		{
			throw new InvalidDataException();
		}
		var hash = bytes.Length == 0 ? "" : BulkSender.Hash(bytes);
		if (hash == _hash && options.AsSpan().SequenceEqual(_options))
		{
			return;
		}
		_version++;
		_hash = hash;
		_bytes = bytes;
		_options = options;
		foreach (var peer in _peers.Values)
		{
			peer.Announce = true;
			peer.Outbound.Clear();
		}
	}

	internal void Join(ulong peer)
	{
		if (peer != 0 && _peers.TryAdd(peer, new Peer()))
		{
			_turns.Enqueue(peer);
		}
	}

	internal void Leave(ulong peer)
	{
		if (!_peers.Remove(peer))
		{
			return;
		}
		for (var count = _turns.Count; count > 0; count--)
		{
			var next = _turns.Dequeue();
			if (next != peer)
			{
				_turns.Enqueue(next);
			}
		}
		display(peer, null, null);
	}

	internal void Clear()
	{
		foreach (var id in _peers.Keys.ToArray())
		{
			Leave(id);
		}
		_decoding.Clear();
		_nextFrame = 0;
	}

	internal void Decoded(string key, bool success)
	{
		_decoding.Remove(key);
		foreach (var pair in _peers)
		{
			var peer = pair.Value;
			if (peer.Hash == key)
			{
				peer.Receiver = null;
				peer.Rejected = !success;
				ShowIfReady(pair.Key, peer);
			}
		}
	}

	private bool ShowIfReady(ulong id, Peer peer)
	{
		if (peer.Hash == null || peer.Rejected || peer.Shown)
		{
			return true;
		}
		if (!available(peer.Hash))
		{
			return false;
		}
		peer.Shown = true;
		peer.Receiver = null;
		display(id, peer.Hash, peer.Options);
		return true;
	}

	// One round-robin budget for the entire room. A slow recipient cannot
	// occupy every slot, and a slow frame never causes a catch-up burst.
	internal void Tick(double now)
	{
		if (now < _nextFrame)
		{
			return;
		}
		_nextFrame = now + 0.1;
		for (var count = _turns.Count; count > 0; count--)
		{
			var id = _turns.Dequeue();
			_turns.Enqueue(id);
			var peer = _peers[id];
			if (peer.Announce || (peer.Version == 0 && peer.Greetings < 5 && now >= peer.NextHello)
				|| (peer.Version != 0 && now >= peer.NextDigest))
			{
				peer.Announce = false;
				var greet = peer.Version == 0;
				peer.NextHello = now + 2;
				// Re-advertise the current revision to participants only. A missed
				// change or restore heals without retransmitting an unchanged image.
				peer.NextDigest = now + 20;
				peer.Greetings++;
				Send(id, greet ? Kind.Hello : Kind.State, _version, writer =>
				{
					writer.Write(_bytes.Length);
					if (_bytes.Length > 0)
					{
						writer.Write(Encoding.ASCII.GetBytes(_hash));
						writer.Write(_options);
					}
				});
				return;
			}
			if (!ShowIfReady(id, peer) && now >= peer.Retry && CanStart(peer))
			{
				if (++peer.Attempts > 6)
				{
					peer.Rejected = true;
					peer.Receiver = null;
					SkinDiagnostics.Warn("transfer timeout");
					continue;
				}
				peer.Receiver ??= new BulkReceiver(new BulkFile(peer.Hash!, peer.Length, peer.Hash!, Chunk));
				var indices = peer.Receiver.Missing().Take(Window).ToArray();
				peer.Expected = indices.Length;
				peer.Retry = now + Math.Max(3, _turns.Count * 1.5);
				Send(id, Kind.Request, peer.Version, writer =>
				{
					foreach (var index in indices)
					{
						writer.Write((byte)index);
					}
				});
				return;
			}
			if (peer.Outbound.Count > 0)
			{
				var index = peer.Outbound.Dequeue();
				var offset = index * Chunk;
				Send(id, Kind.Slice, _version, writer =>
				{
					writer.Write((byte)index);
					writer.Write(_bytes, offset, Math.Min(Chunk, _bytes.Length - offset));
				});
				return;
			}
		}
	}

	private bool CanStart(Peer peer) => peer.Receiver != null
		|| (_decoding.Count + Receivers < MaxReceiving && !_decoding.Contains(peer.Hash!)
			&& !_peers.Values.Any(p => p.Hash == peer.Hash && p.Receiver != null));

	private void Send(ulong id, Kind kind, long version, Action<BinaryWriter> fill)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		writer.Write((byte)Wire);
		writer.Write((byte)kind);
		writer.Write(version);
		fill(writer);
		send(id, stream.ToArray());
	}

	internal void Receive(ulong id, ReadOnlyMemory<byte> data)
	{
		if (!_peers.TryGetValue(id, out var peer) || data.Length is < 10 or > (Chunk + 11))
		{
			return;
		}
		try
		{
			using var stream = new MemoryStream(data.ToArray(), false);
			using var reader = new BinaryReader(stream);
			if (reader.ReadByte() != Wire)
			{
				return;
			}
			var kind = (Kind)reader.ReadByte();
			var version = reader.ReadInt64();
			switch (kind)
			{
				case Kind.Hello:
				case Kind.State:
					ReadState(id, peer, version, reader);
					if (kind == Kind.Hello)
					{
						peer.Announce = true;
					}
					break;
				case Kind.Request when version == _version && data.Length <= 10 + Window:
					peer.Outbound.Clear();
					while (stream.Position < stream.Length)
					{
						var index = reader.ReadByte();
						if (index * Chunk < _bytes.Length && !peer.Outbound.Contains(index))
						{
							peer.Outbound.Enqueue(index);
						}
					}
					break;
				case Kind.Slice when version == peer.Version && peer.Receiver != null:
					Take(peer, new BulkChunk(reader.ReadByte(), reader.ReadBytes(Chunk)));
					break;
			}
		}
		catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
		{
			SkinDiagnostics.Warn("incoming appearance");
		}
	}

	private void ReadState(ulong id, Peer peer, long version, BinaryReader reader)
	{
		if (version <= peer.Version)
		{
			return;
		}
		var length = reader.ReadInt32();
		if (length is < 0 or > SkinBundle.ByteLimit)
		{
			throw new InvalidDataException();
		}
		string? hash = null;
		SkinSyncSettings? options = null;
		if (length > 0)
		{
			hash = Encoding.ASCII.GetString(reader.ReadBytes(64));
			if (hash.Length != 64 || !hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
			{
				throw new InvalidDataException();
			}
			options = SkinOptionsCodec.Decode(reader.ReadBytes(SkinOptionsCodec.Limit + 1));
		}
		else if (reader.BaseStream.Position != reader.BaseStream.Length)
		{
			throw new InvalidDataException();
		}

		if (hash != peer.Hash || length != peer.Length)
		{
			peer.Receiver = null;
			display(id, null, null);
		}
		if (peer.Version == 0 && peer.NextDigest == double.MaxValue)
		{
			peer.Announce = true;
		}
		peer.Version = version;
		peer.Hash = hash;
		peer.Options = options;
		peer.Length = length;
		peer.Retry = 0;
		peer.Attempts = 0;
		peer.Shown = false;
		peer.Rejected = false;
		ShowIfReady(id, peer);
	}

	private void Take(Peer peer, BulkChunk chunk)
	{
		var receiver = peer.Receiver!;
		if (receiver.Take(chunk) != BulkChunkVerdict.Accepted)
		{
			return;
		}
		peer.Attempts = 0;
		if (--peer.Expected <= 0)
		{
			peer.Retry = 0;
		}
		if (!receiver.Complete)
		{
			return;
		}
		peer.Receiver = null;
		var bytes = receiver.TryAssemble();
		if (bytes == null)
		{
			peer.Rejected = true;
			SkinDiagnostics.Warn("skin integrity");
			return;
		}
		_decoding.Add(peer.Hash!);
		received(peer.Hash!, bytes);
	}
}
