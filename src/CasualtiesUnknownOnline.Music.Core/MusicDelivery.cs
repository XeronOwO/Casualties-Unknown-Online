using System;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace CasualtiesUnknownOnline.Music;

/// <summary>One destination's contiguous prefix. Repeated requests for a gap reopen the window, including a lost last chunk.</summary>
internal sealed class MusicDelivery(double now)
{
	private int _next;
	private double _sendAt;
	private double _retryAt;
	private double _advertiseAt;
	private bool _requested;

	internal int Prefix { get; private set; }
	internal double ProgressAt { get; private set; } = now;
	internal bool Ready { get; set; }
	internal bool Waiting { get; set; } = true;

	internal void Request(int prefix, double time)
	{
		if (prefix < Prefix || Ready)
		{
			return;
		}

		if (prefix > Prefix)
		{
			ProgressAt = time;
			Prefix = prefix;
		}

		if (!_requested || time >= _retryAt)
		{
			_next = prefix;
			_retryAt = time + 1.1d;
		}
		else
		{
			_next = Math.Max(_next, prefix);
		}

		_requested = true;
	}

	internal void Tick(double time, BulkFile file, string format, byte[] bytes, Action<ModValue> send)
	{
		if (Ready)
		{
			return;
		}

		if (!_requested)
		{
			if (time >= _advertiseAt)
			{
				_advertiseAt = time + 1d;
				send(MusicWire.Announce(file, format));
			}

			return;
		}

		if (time >= _sendAt && _next < file.ChunkCount && _next < Prefix + BulkTransferPolicy.DefaultWindow)
		{
			_sendAt = time + 0.07d;
			send(MusicWire.Slice(file, _next++, bytes));
		}
	}
}
