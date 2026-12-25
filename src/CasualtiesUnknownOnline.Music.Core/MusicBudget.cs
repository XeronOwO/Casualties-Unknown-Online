using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Share a per-peer budget between all speakers. Leave headroom under CUO's 20 mod messages/s.</summary>
internal sealed class MusicBudget
{
	private double _at;
	private double _tokens = 5;
	private double _dataAt;

	private MusicDelivery? _pending;
	private int _ahead;
	private string _id = "";
	private byte[]? _page;

	internal void Queue(MusicDelivery sender, string id, byte[] page, int ahead)
	{
		if (_pending == null || ahead < _ahead || (ahead == _ahead && sender.LastSent < _pending.LastSent))
		{
			_pending = sender;
			_id = id;
			_page = page;
			_ahead = ahead;
		}
	}

	internal void Flush(double now, ulong peer, Action<ulong, ModValue> send)
	{
		if (_pending != null && _page != null && Take(now, true))
		{
			send(peer, MusicWire.Slice(_id, _pending.Sent(now), _page));
		}
		_pending = null;
		_page = null;
	}

	internal bool Take(double now, bool audio)
	{
		_tokens = Math.Min(5, _tokens + (now - _at) * 15);
		_at = now;
		if (_tokens < 1 || (audio && (now < _dataAt || _tokens < 2)))
		{
			return false;
		}
		_tokens--;
		if (audio)
		{
			_dataAt = now + 0.095;
		}
		return true;
	}
}
