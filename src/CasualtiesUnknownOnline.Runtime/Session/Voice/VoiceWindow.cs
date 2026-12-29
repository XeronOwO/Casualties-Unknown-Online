using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

/// <summary>Accept a small reorder window once. A new key press does not refill the sender's budget.</summary>
internal sealed class VoiceWindow(ulong link)
{
	internal ulong Link => link;
	internal ulong Outgoing { get; set; }
	private ulong _stream;
	private uint _highest;
	private uint _seen;
	private long _last;
	private const int Burst = 12 * 20;
	private int _credit = Burst;

	internal bool Accept(ulong stream, uint number, long now, out bool first)
	{
		first = stream > _stream;
		var elapsed = unchecked((int)(now - _last));
		_last = now;
		_credit = Math.Min(Burst, _credit + Math.Clamp(elapsed, 0, Burst));
		if (stream < _stream || _credit < 18)
		{
			return false;
		}

		if (first)
		{
			_stream = stream;
			_highest = number;
			_seen = 0;
		}
		if (number > _highest)
		{
			var delta = number - _highest;
			_seen = delta >= 32 ? 0 : _seen << (int)delta;
			_highest = number;
		}
		var age = _highest - number;
		if (age >= 8 || (_seen & (1u << (int)age)) != 0)
		{
			return false;
		}
		_seen |= 1u << (int)age;
		_credit -= 18;
		return true;
	}
}
