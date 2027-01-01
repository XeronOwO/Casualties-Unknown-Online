using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SkinSyncMod;

/// <summary>Only render keys enter this table. A peer never supplies a filesystem name.</summary>
internal static class SkinAssets
{
	private static readonly Dictionary<string, Dictionary<string, byte[]>> Packs = new(StringComparer.Ordinal);

	internal static Dictionary<string, byte[]>? GetInMemory(string key) =>
		Packs.TryGetValue(key, out var assets) ? assets : null;

	internal static void Install(string key, Dictionary<string, byte[]> assets) => Packs[key] = assets;

	internal static void Remove(string key)
	{
		if (Packs.Remove(key))
		{
			SkinApplier.Retire(key);
		}
	}

	internal static bool IsPngDimensionsSafe(byte[] data, string context) => Pixels(data) > 0;

	internal static int Pixels(byte[] bytes)
	{
		if (bytes.Length < 33 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
			|| BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(8)) != 13
			|| BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(12)) != 0x49484452)
		{
			return 0;
		}
		var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16));
		var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
		return width is > 0 and <= 4096 && height is > 0 and <= 4096 && width * height <= 2097152
			? width * height : 0;
	}

	// Drop author, text, time, application data and trailing bytes. Keep only
	// the image stream, palette and transparency used by the renderer.
	internal static byte[] Image(byte[] input)
	{
		if (Pixels(input) == 0)
		{
			throw new InvalidDataException();
		}
		using var result = new MemoryStream();
		result.Write(input, 0, 8);
		var hasData = false;
		for (var offset = 8; offset <= input.Length - 12;)
		{
			var size = BinaryPrimitives.ReadInt32BigEndian(input.AsSpan(offset));
			if (size < 0 || size > input.Length - offset - 12)
			{
				throw new InvalidDataException();
			}
			var kind = Encoding.ASCII.GetString(input, offset + 4, 4);
			if (kind == "IHDR" && offset != 8)
			{
				throw new InvalidDataException();
			}
			if (kind is "IHDR" or "PLTE" or "tRNS" or "IDAT" or "IEND")
			{
				result.Write(input, offset, size + 12);
			}
			hasData |= kind == "IDAT" && size > 0;
			if (kind == "IEND" && size == 0 && hasData)
			{
				return result.ToArray();
			}
			offset += size + 12;
		}
		throw new InvalidDataException();
	}
}
