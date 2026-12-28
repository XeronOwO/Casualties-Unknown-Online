using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>Only bounded PNG data embedded directly in the owner's manifest may reach the image decoder.</summary>
internal static class ModPngResource
{
	internal static byte[]? Read(Assembly owner, string name)
	{
		var info = owner.GetManifestResourceInfo(name);
		if (info is null || info.ReferencedAssembly is not null || info.FileName is not null
			|| (info.ResourceLocation & ResourceLocation.Embedded) == 0)
		{
			return null;
		}

		using var stream = owner.GetManifestResourceStream(name);
		if (stream is null || stream.Length is < 33 or > 1048576)
		{
			return null;
		}

		using var reader = new BinaryReader(stream);
		var bytes = reader.ReadBytes((int)stream.Length);
		return bytes.Length == stream.Length && ValidHeader(bytes) ? bytes : null;
	}

	internal static bool ValidHeader(byte[] bytes)
	{
		uint Field(int offset) => BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4));
		return bytes.Length >= 33 && Field(0) == 0x89504E47 && Field(4) == 0x0D0A1A0A
			&& Field(8) == 13 && Field(12) == 0x49484452 && Field(16) is > 0 and <= 512 && Field(20) is > 0 and <= 512;
	}
}
