using System;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Only the selected format, length and content hash travel. The sender's path and file name stay private.</summary>
internal static class MusicWire
{
	internal const string Upload = "music.request";
	internal const string Download = "music.room";
	internal const int MaximumBytes = 48 * 1024 * 1024;
	internal const int ChunkSize = BulkTransferPolicy.MaximumChunkBytes;
	internal const string Offer = "offer", Chunk = "chunk", Want = "want", Ready = "ready", Start = "start", Hold = "hold", Stop = "stop";

	internal static bool Supported(string format) => format is ".mp3" or ".wav" or ".ogg";

	internal static ModValue Announce(BulkFile file, string format) =>
		ModValue.Map(("id", ModValue.Text(file.Id)), ("kind", ModValue.Text(Offer)), ("size", ModValue.Integer(file.Length)),
			("format", ModValue.Text(format)), ("digest", ModValue.Text(file.Sha256)));

	internal static ModValue Signal(string kind, string id, long value = 0, long echo = 0) =>
		ModValue.Map(("id", ModValue.Text(id)), ("kind", ModValue.Text(kind)), ("value", ModValue.Integer(value)), ("echo", ModValue.Integer(echo)));

	internal static ModValue Slice(BulkFile file, int index, byte[] contents)
	{
		var bytes = new byte[file.LengthOf(index)];
		Buffer.BlockCopy(contents, file.OffsetOf(index), bytes, 0, bytes.Length);
		return ModValue.Map(("id", ModValue.Text(file.Id)), ("kind", ModValue.Text(Chunk)), ("value", ModValue.Integer(index)), ("data", ModValue.Binary(bytes)));
	}

	internal static string Text(ModValue frame, string key) =>
		frame.TryGetField(key, out var entry) && entry.TryGetText(out var text) ? text : string.Empty;

	internal static long Number(ModValue frame, string key = "value") =>
		frame.TryGetField(key, out var entry) && entry.TryGetInteger(out var number) ? number : long.MinValue;

	internal static BulkFile? ReadOffer(ModValue frame)
	{
		var size = Number(frame, "size");
		var id = Text(frame, "id");
		var hash = Text(frame, "digest");
		if (!Guid.TryParseExact(id, "N", out _) || !Supported(Text(frame, "format"))
			|| size is <= 0 or > MaximumBytes || hash.Length != 64)
		{
			return null;
		}

		foreach (var c in hash)
		{
			if (c is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
			{
				return null;
			}
		}

		return new BulkFile(id, (int)size, hash, ChunkSize);
	}

	internal static BulkChunk? ReadChunk(ModValue frame, BulkFile file)
	{
		var index = Number(frame);
		return index >= 0 && index < file.ChunkCount && frame.TryGetField("data", out var data)
			&& data.TryGetBinary(out var bytes) && bytes.Length == file.LengthOf((int)index)
			? new BulkChunk((int)index, bytes.ToArray()) : null;
	}
}
