using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace CasualtiesUnknownOnline.Music;

/// <summary>
/// A member uploads once to the host. The host verifies, serves the current track to each listener, and
/// chooses a start only after decoding. Each listener estimates transit from its own echoed monotonic clock.
/// No synchronized system clocks, streaming buffer or persistent library are required.
/// </summary>
internal sealed class MusicShareService(bool isHost, IMusicOutput output, Func<double> clock, Action<ulong, ModValue> send)
{
	private const double Stall = 20d;
	private const double Lead = 1.5d;
	private readonly Dictionary<ulong, MusicDelivery> _listeners = [];
	private readonly HashSet<ulong> _members = [];
	private readonly Queue<string> _retired = [];
	private BulkFile? _track;
	private string _format = "";
	private byte[]? _verified;
	private BulkReceiver? _incoming;
	private MusicDelivery? _upload;
	private ulong _owner;
	private bool _mine;
	private double _progressAt;
	private double _pollAt;
	private double _start = double.PositiveInfinity;
	private bool _playing;
	private int _prefix;
	private int _lastRequest = -1;
	private double _waitingSince;
	private double _nextCorrection;
	private long _observed = -1;

	internal bool Active => _track != null;
	internal bool Mine => _mine;
	internal bool Playing => _playing;
	internal bool Hosting => isHost;
	internal string? CurrentId => _track?.Id;

	internal int Percent
	{
		get
		{
			if (_track == null)
			{
				return 0;
			}

			var count = _track.ChunkCount;
			var progress = _incoming != null ? _prefix : _upload?.Prefix ?? count;
			foreach (var listener in _listeners.Values)
			{
				if (listener.Waiting && !listener.Ready)
				{
					progress = Math.Min(progress, listener.Prefix);
				}
			}

			return progress * 100 / count;
		}
	}

	internal void Join(ulong member)
	{
		if (!isHost || member == 0 || !_members.Add(member) || _track == null || member == _owner)
		{
			return;
		}

		_listeners[member] = new MusicDelivery(clock()) { Waiting = false };
	}

	internal void Leave(ulong member)
	{
		_members.Remove(member);
		_listeners.Remove(member);
		if (_owner == member)
		{
			if (_verified == null)
			{
				Cancel(failed: true);
			}
			else
			{
				_owner = 0;
			}
		}
	}

	internal bool Share(string format, byte[] bytes)
	{
		if (!MusicWire.Supported(format) || bytes.Length is 0 or > MusicWire.MaximumBytes)
		{
			return false;
		}

		Cancel();
		var file = new BulkFile(Guid.NewGuid().ToString("N"), bytes.Length, BulkSender.Hash(bytes), MusicWire.ChunkSize);
		Begin(file, format, 0, mine: true);
		Prepare(bytes);
		if (!isHost)
		{
			_upload = new MusicDelivery(clock());
		}
		return true;
	}

	private void Begin(BulkFile file, string format, ulong owner, bool mine)
	{
		_track = file;
		_format = format;
		_owner = owner;
		_mine = mine;
		_progressAt = _waitingSince = clock();
		if (!mine)
		{
			_incoming = new BulkReceiver(file);
		}

		if (isHost)
		{
			foreach (var id in _members)
			{
				_listeners[id] = new MusicDelivery(_progressAt);
			}
		}
		output.Notice(mine ? "sending" : "receiving");
	}

	private void Prepare(byte[] bytes)
	{
		_incoming = null;
		_verified = bytes;
		_progressAt = _waitingSince = clock();
		_pollAt = 0;
		output.Prepare(_format, bytes);
	}

	internal void Receive(ulong sender, ModValue frame)
	{
		if (isHost && !_members.Contains(sender))
		{
			return;
		}

		var id = MusicWire.Text(frame, "id");
		var kind = MusicWire.Text(frame, "kind");
		if (kind == MusicWire.Offer && id != _track?.Id)
		{
			if (_retired.Contains(id) || MusicWire.ReadOffer(frame) is not { } file)
			{
				return;
			}
			if (isHost && _track != null && !_playing && _owner != sender)
			{
				send(sender, MusicWire.Signal(MusicWire.Stop, id));
				return;
			}

			Cancel(notify: isHost);
			Begin(file, MusicWire.Text(frame, "format"), sender, mine: false);
		}

		if (_track == null || _track.Id != id)
		{
			return;
		}

		var now = clock();
		var value = MusicWire.Number(frame);
		if (kind == MusicWire.Stop)
		{
			if (!isHost || sender == _owner)
			{
				Cancel(notify: isHost);
			}
			else
			{
				_listeners.Remove(sender);
			}
			return;
		}

		if (kind == MusicWire.Chunk && _incoming != null && (!isHost || sender == _owner)
			&& MusicWire.ReadChunk(frame, _track) is { } chunk)
		{
			Accept(chunk, now);
			return;
		}

		if (kind == MusicWire.Want && value >= 0 && value < _track.ChunkCount && _verified != null)
		{
			var peer = isHost ? _listeners.GetValueOrDefault(sender) : _upload;
			peer?.Request((int)value, now);
			return;
		}

		if (isHost && kind == MusicWire.Ready && value >= 0 && _listeners.TryGetValue(sender, out var listener))
		{
			listener.Ready = true;
			if (double.IsPositiveInfinity(_start))
			{
				send(sender, MusicWire.Signal(MusicWire.Hold, id, sender == _owner && _verified == null ? 0 : 1));
			}
			else
			{
				var position = _playing ? output.Position : now - _start;
				send(sender, MusicWire.Signal(MusicWire.Start, id, (long)(position * 1000), value));
			}
			return;
		}

		if (!isHost && kind == MusicWire.Hold)
		{
			_progressAt = now;
			if (value == 1)
			{
				_upload = null;
			}
		}
		else if (!isHost && kind == MusicWire.Start && _verified != null && output.Ready
			&& value is >= -3000 and <= 86400000 && MusicWire.Number(frame, "echo") is var echoed && echoed >= 0)
		{
			var roundTrip = now - echoed / 1000d;
			if (roundTrip is < 0d or > 10d || echoed <= _observed)
			{
				return;
			}

			_observed = echoed;
			var position = value / 1000d + roundTrip / 2d;
			if (double.IsPositiveInfinity(_start))
			{
				_start = now - position;
				_upload = null;
			}
			else if (_playing && roundTrip <= 0.8 && position >= 0 && position < output.Duration)
			{
				_start = now - position;
				Correct(position, now);
			}
		}
	}

	private void Correct(double position, double now)
	{
		if (now >= _nextCorrection && Math.Abs(output.Position - position) > 0.18d && !output.Ended)
		{
			output.Seek(position);
			_nextCorrection = now + 2d;
		}
	}

	private void Accept(BulkChunk chunk, double now)
	{
		if (_incoming == null || _incoming.Take(chunk) != BulkChunkVerdict.Accepted)
		{
			return;
		}

		_progressAt = now;
		_prefix = _incoming.ContiguousPrefix();
		if (!_incoming.Complete)
		{
			return;
		}

		if (_incoming.TryAssemble() is not { } bytes)
		{
			Cancel(failed: true);
			return;
		}
		Prepare(bytes);
	}

	internal void Tick()
	{
		if (_track is not { } file)
		{
			return;
		}

		var now = clock();
		if ((_incoming != null && now - _progressAt > Stall) ||
			(_verified != null && (output.Failed || (!output.Ready && !_playing && now - _waitingSince > Stall))))
		{
			Cancel(failed: true);
			return;
		}

		if (_incoming != null)
		{
			if (now >= _pollAt || _prefix - _lastRequest >= 4)
			{
				_lastRequest = _prefix;
				_pollAt = now + 0.45d;
				send(_owner, MusicWire.Signal(MusicWire.Want, file.Id, _prefix));
			}
			return;
		}

		if (isHost)
		{
			ServiceListeners(file, now);
		}
		else if (double.IsPositiveInfinity(_start))
		{
			_upload?.Tick(now, file, _format, _verified!, frame => send(0, frame));
			if (now - (_upload?.ProgressAt ?? _progressAt) > Stall)
			{
				Cancel(failed: true);
				return;
			}
			if (output.Ready && now >= _pollAt)
			{
				_pollAt = now + 0.35d;
				send(0, MusicWire.Signal(MusicWire.Ready, file.Id, (long)(now * 1000)));
			}
		}

		if (!_playing && now >= _start)
		{
			var position = now - _start;
			if (position >= output.Duration || !output.Play(position))
			{
				Cancel(failed: position < output.Duration);
				return;
			}
			_playing = true;
			_pollAt = _nextCorrection = now + 0.35d;
			output.Notice("playing");
		}

		if (_playing && !isHost)
		{
			if (now >= _pollAt)
			{
				_pollAt = now + 2d;
				send(0, MusicWire.Signal(MusicWire.Ready, file.Id, (long)(now * 1000)));
			}
			Correct(now - _start, now);
		}

		if (_playing && (output.Ended || now - _start >= output.Duration))
		{
			Cancel();
		}
	}

	private void ServiceListeners(BulkFile file, double now)
	{
		var waiting = false;
		foreach (var pair in _listeners.ToArray())
		{
			var peer = pair.Value;
			if (peer.Ready)
			{
				continue;
			}
			if (now - Math.Max(_waitingSince, peer.ProgressAt) > Stall)
			{
				_listeners.Remove(pair.Key);
				send(pair.Key, MusicWire.Signal(MusicWire.Stop, file.Id));
				output.Notice("skipped");
				continue;
			}

			waiting |= peer.Waiting;
			if (pair.Key != _owner)
			{
				peer.Tick(now, file, _format, _verified!, frame => send(pair.Key, frame));
			}
		}

		if (!waiting && output.Ready && double.IsPositiveInfinity(_start))
		{
			_start = now + Lead;
		}
	}

	internal void Cancel(bool notify = true, bool failed = false)
	{
		if (_track == null)
		{
			return;
		}

		var id = _track.Id;
		_retired.Enqueue(id);
		if (_retired.Count > 32)
		{
			_retired.Dequeue();
		}
		_track = null;
		if (notify)
		{
			var stop = MusicWire.Signal(MusicWire.Stop, id);
			if (isHost)
			{
				foreach (var member in _members)
				{
					send(member, stop);
				}
			}
			else
			{
				send(0, stop);
			}
		}

		output.Clear();
		if (failed)
		{
			output.Notice("failed");
		}
		_listeners.Clear();
		_verified = null;
		_upload = null;
		_incoming = null;
		_playing = _mine = false;
		_start = double.PositiveInfinity;
		_prefix = 0;
		_lastRequest = -1;
		_owner = 0;
		_observed = -1;
		_pollAt = 0;
	}
}
