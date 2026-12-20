using System;
using System.IO;
using System.Net.Sockets;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>
/// Big-endian IP-direct frame lengths and fingerprint prefixes.
/// </summary>
internal static class IpDirectFrames
{
	internal static void WriteInt32(byte[] buffer, int offset, int value)
	{
		buffer[offset] = (byte)(value >> 24);
		buffer[offset + 1] = (byte)(value >> 16);
		buffer[offset + 2] = (byte)(value >> 8);
		buffer[offset + 3] = (byte)value;
	}

	internal static int ReadInt32(byte[] buffer, int offset) =>
		(buffer[offset] << 24) | (buffer[offset + 1] << 16) | (buffer[offset + 2] << 8) | buffer[offset + 3];

	internal static ulong ReadUInt64(byte[] buffer, int offset)
	{
		ulong value = 0;
		for (var i = 0; i < 8; i++)
		{
			value = (value << 8) | buffer[offset + i];
		}

		return value;
	}

	/// <summary>Reads exactly <paramref name="count"/> bytes, returning null on EOF or when the timeout passes with nothing readable.</summary>
	internal static byte[]? ReadExactly(NetworkStream stream, int count, int timeoutMs)
	{
		var buffer = new byte[count];
		var read = 0;

		// The socket's own read timeout is the wait: a read returns the moment bytes arrive and throws
		// when the budget passes, so nothing here sleeps or polls DataAvailable (measured 2026-11-29: this
		// method slept 10 ms a turn while the frame it wanted was already on the wire).
		var previousTimeout = stream.ReadTimeout;
		var started = Environment.TickCount;

		try
		{
			while (read < count)
			{
				if (timeoutMs > 0)
				{
					var remaining = timeoutMs - unchecked(Environment.TickCount - started);
					if (remaining <= 0)
					{
						return null;
					}

					stream.ReadTimeout = remaining;
				}

				var n = stream.Read(buffer, read, count - read);
				if (n == 0)
				{
					return null;
				}

				read += n;
			}
		}
		catch (IOException)
		{
			// Nothing readable inside the budget: the caller gets the same null as an EOF.
			return null;
		}
		finally
		{
			if (timeoutMs > 0)
			{
				stream.ReadTimeout = previousTimeout;
			}
		}

		return buffer;
	}
}
