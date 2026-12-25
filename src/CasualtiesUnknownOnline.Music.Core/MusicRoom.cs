using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Route playback by item identity. The host checks custody only at selection time.
/// Once started, the speaker belongs to the item even when it changes hands.</summary>
internal sealed class MusicRoom(bool hosting, Func<double> clock, Action<ulong, ModValue> send,
	Func<ulong, MusicTrack, IMusicOutput> createOutput, Func<ulong, ulong, bool> canUse, Func<bool> inWorld)
{
	private const int MaxDevices = 8;
	private readonly Dictionary<ulong, MusicShareService> _devices = [];
	private readonly Dictionary<string, MusicShareService> _songs = [];
	private readonly Dictionary<ulong, MusicBudget> _members = [];
	private readonly MusicBudget _upload = new();
	internal IReadOnlyDictionary<ulong, MusicShareService> Devices => _devices;
	private readonly Queue<string> _retired = [];
	private readonly List<MusicShareService> _finished = [];

	internal bool Hosting => hosting;

	internal void Join(ulong peer)
	{
		if (hosting && peer != 0 && _members.TryAdd(peer, new MusicBudget()))
		{
			foreach (var song in _devices.Values)
			{
				song.Join(peer, _members[peer]);
			}
		}
	}

	internal void Leave(ulong peer)
	{
		_members.Remove(peer);
		foreach (var song in _devices.Values)
		{
			song.Leave(peer);
		}
	}

	internal bool Play(ulong device, IMusicOutput local, MusicTrack track)
	{
		if (!CanOpen(device))
		{
			local.Clear();
			return false;
		}
		Open(device, Guid.NewGuid().ToString("N"), local, track, true, 0);
		return true;
	}

	private bool CanOpen(ulong device) => device != 0 && (_devices.Count < MaxDevices || _devices.ContainsKey(device));

	private void Open(ulong device, string id, IMusicOutput output, MusicTrack track, bool local, ulong sender)
	{
		if (_devices.TryGetValue(device, out var old))
		{
			Retire(old, notify: hosting || old.Local);
		}

		var song = new MusicShareService(hosting, device, id, output, track, local, sender, _upload, clock, send);
		_devices.Add(device, song);
		_songs.Add(id, song);
		foreach (var peer in _members.Keys)
		{
			song.Join(peer, _members[peer]);
		}
	}

	internal void Receive(ulong sender, ModValue frame)
	{
		if (hosting && !_members.ContainsKey(sender))
		{
			return;
		}

		var id = MusicWire.Text(frame, "id");
		if (_songs.TryGetValue(id, out var song))
		{
			song.Receive(sender, frame);
			return;
		}

		if (MusicWire.Text(frame, "kind") != MusicWire.Offer || _retired.Contains(id)
			|| MusicWire.ReadOffer(frame) is not { } track || !frame.TryGetField("device", out var field)
			|| !field.TryGetInteger(out var value))
		{
			return;
		}

		var device = unchecked((ulong)value);
		if (!CanOpen(device) || !inWorld() || (hosting && !canUse(sender, device)))
		{
			// The handshake can precede scene loading or a pickup commit. Leave the offer unacknowledged
			// so the next advertisement retries in the actual world, at its then-current playhead.
			return;
		}

		Open(device, id, createOutput(device, track), track, false, sender);
	}

	internal void Tick()
	{
		foreach (var song in _devices.Values)
		{
			song.Tick();
			if (song.Finished)
			{
				_finished.Add(song);
			}
		}
		var now = clock();
		foreach (var pair in _members)
		{
			pair.Value.Flush(now, pair.Key, send);
		}
		_upload.Flush(now, 0, send);
		foreach (var song in _finished)
		{
			Retire(song, notify: hosting || song.Local);
		}
		_finished.Clear();
	}

	private void Retire(MusicShareService song, bool notify)
	{
		_devices.Remove(song.Device);
		_songs.Remove(song.Id);
		_retired.Enqueue(song.Id);
		if (_retired.Count > 128)
		{
			_retired.Dequeue();
		}
		song.Close(notify);
	}

	internal void Clear()
	{
		foreach (var song in _devices.Values)
		{
			song.Close(false);
		}
		_devices.Clear();
		_songs.Clear();
		_members.Clear();
		_retired.Clear();
	}
}
