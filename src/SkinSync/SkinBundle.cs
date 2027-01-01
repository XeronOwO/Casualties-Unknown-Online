using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SkinSyncMod;

internal static class SkinBundle
{
	internal const int ByteLimit = 2 * 1024 * 1024;
	internal const int FileLimit = 512 * 1024;
	internal const int PixelLimit = 4 * 1024 * 1024;
	internal const int EntryLimit = 256;
	private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

	internal static byte[] Encode(Dictionary<string, byte[]> files)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream, Utf8);
		writer.Write(files.Count);
		foreach (var entry in files.OrderBy(x => x.Key, StringComparer.Ordinal))
		{
			var key = Utf8.GetBytes(entry.Key);
			if (key.Length > 256 || entry.Value.Length > FileLimit || stream.Length + key.Length + 6 + entry.Value.Length > ByteLimit)
			{
				throw new InvalidDataException();
			}
			writer.Write((ushort)key.Length);
			writer.Write(key);
			writer.Write(entry.Value.Length);
			writer.Write(entry.Value);
		}
		return stream.ToArray();
	}

	internal static Dictionary<string, byte[]> Decode(byte[] bytes)
	{
		if (bytes.Length > ByteLimit)
		{
			throw new InvalidDataException();
		}
		using var stream = new MemoryStream(bytes, false);
		using var reader = new BinaryReader(stream, Utf8);
		var count = reader.ReadInt32();
		if (count is <= 0 or > EntryLimit)
		{
			throw new InvalidDataException();
		}
		var remaining = PixelLimit;
		var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
		for (var i = 0; i < count; i++)
		{
			var length = reader.ReadUInt16();
			if (length is 0 or > 256)
			{
				throw new InvalidDataException();
			}
			var key = Utf8.GetString(reader.ReadBytes(length));
			var size = reader.ReadInt32();
			if (size is <= 0 or > FileLimit || size > stream.Length - stream.Position
				|| !SkinLibrary.ValidKey(key) || files.ContainsKey(key))
			{
				throw new InvalidDataException();
			}
			var content = reader.ReadBytes(size);
			if (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				content = SkinAssets.Image(content);
				remaining -= SkinAssets.Pixels(content);
				if (remaining < 0)
				{
					throw new InvalidDataException();
				}
			}
			else
			{
				content = SkinMetadata.Normalize(key, content);
			}
			files.Add(key, content);
		}
		if (stream.Position != stream.Length || remaining == PixelLimit)
		{
			throw new InvalidDataException();
		}
		return files;
	}
}
