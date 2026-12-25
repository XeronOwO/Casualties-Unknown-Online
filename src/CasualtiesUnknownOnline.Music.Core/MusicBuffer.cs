using System;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Compressed pages are reusable until this selection ends. Holes behind the cursor never block a seek.</summary>
internal sealed class MusicBuffer(MusicTrack track)
{
	private readonly byte[]?[] _pages = new byte[track.Pages][];
	private int _cursor;
	private int _from;
	internal MusicTrack Track => track;
	internal int Count { get; private set; }
	internal byte[]? this[int index] => index >= 0 && index < _pages.Length ? _pages[index] : null;

	internal int Need(int from)
	{
		var next = from >= _from ? Math.Max(from, _cursor) : from;
		_from = from;
		while (next < track.Pages && _pages[next] != null)
		{
			next++;
		}
		_cursor = next;
		return Math.Min(next, track.Pages);
	}

	internal void Accept(ModValue frame)
	{
		var page = MusicWire.Number(frame, "index");
		if (page < 0 || page >= track.Pages || _pages[page] != null || !frame.TryGetField("data", out var data)
			|| !data.TryGetBinary(out var bytes) || bytes.Length != track.PageBytes)
		{
			return;
		}

		var copy = bytes.ToArray();
		if (BulkSender.Hash(copy) == MusicWire.Text(frame, "digest"))
		{
			Add((int)page, copy);
		}
	}

	internal void Add(int index, byte[] bytes)
	{
		_pages[index] = bytes;
		Count++;
	}
}
