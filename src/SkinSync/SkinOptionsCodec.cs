using System.IO;
using System.Text;

namespace SkinSyncMod;

// Keep the per-wearer adjustment separate from the shared texture identity.
internal static class SkinOptionsCodec
{
	internal const int Limit = 12 * 1024;
	private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

	internal static byte[] Encode(SkinSyncSettings value)
	{
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream, Utf8);
		var tail = value.Tail;
		writer.Write(tail.Enabled);
		writer.Write(tail.FrontGuard);
		writer.Write(tail.Segments);
		writer.Write(tail.ConstraintIters);
		writer.Write(tail.Damping);
		writer.Write(tail.SpeedDamping);
		writer.Write(tail.Stiffness);
		writer.Write(tail.GravityX);
		writer.Write(tail.GravityY);
		writer.Write(tail.WindFreq);
		writer.Write(tail.WindAmp);
		writer.Write(tail.SpeedDisturb);
		writer.Write(tail.MaxBendDeg);
		writer.Write(tail.AnchorFollow);
		writer.Write(tail.Smoothness);
		writer.Write(tail.FrontGuardMargin);
		writer.Write(tail.MaxStep);
		writer.Write(tail.MaxFixedDt);
		writer.Write(value.Accessories.Count);
		foreach (var pair in value.Accessories)
		{
			var id = Utf8.GetBytes(pair.Key);
			if (id.Length > 128)
			{
				throw new InvalidDataException();
			}
			writer.Write((byte)id.Length);
			writer.Write(id);
			var item = pair.Value;
			writer.Write(item.Enabled ?? true);
			writer.Write(item.OffX ?? 0);
			writer.Write(item.OffY ?? 0);
			writer.Write(item.Rotation ?? 0f);
			writer.Write(item.ZOrder ?? 0);
		}
		return stream.ToArray();
	}

	internal static SkinSyncSettings Decode(byte[] data)
	{
		if (data.Length > Limit)
		{
			throw new InvalidDataException();
		}
		using var stream = new MemoryStream(data, false);
		using var reader = new BinaryReader(stream, Utf8);
		var settings = new SkinSyncSettings
		{
			Tail = new TailDeformParams
			{
				Enabled = reader.ReadBoolean(),
				FrontGuard = reader.ReadBoolean(),
				Segments = Integer(2, 32),
				ConstraintIters = Integer(1, 16),
				Damping = Number(0, 1),
				SpeedDamping = Number(0, 1),
				Stiffness = Number(0, 2),
				GravityX = Number(-10, 10),
				GravityY = Number(-10, 10),
				WindFreq = Number(0, 10),
				WindAmp = Number(0, 1),
				SpeedDisturb = Number(0, 1),
				MaxBendDeg = Number(0, 180),
				AnchorFollow = Number(0, 1),
				Smoothness = Number(0, 1),
				FrontGuardMargin = Number(0, 1),
				MaxStep = Number(0.001f, 1),
				MaxFixedDt = Number(0.005f, 0.05f),
			},
		};

		var count = Integer(0, 64);
		for (var index = 0; index < count; index++)
		{
			var id = Utf8.GetString(reader.ReadBytes(reader.ReadByte()));
			if (!SkinMetadata.SafeIdentifier(id) || settings.Accessories.ContainsKey(id))
			{
				throw new InvalidDataException();
			}
			settings.Accessories.Add(id, new SkinSyncSettings.AccessoryOverride
			{
				Enabled = reader.ReadBoolean(),
				OffX = Integer(-1024, 1024),
				OffY = Integer(-1024, 1024),
				Rotation = Number(-360, 360),
				ZOrder = Integer(-128, 128),
			});
		}
		if (stream.Position != stream.Length)
		{
			throw new InvalidDataException();
		}
		return settings;

		int Integer(int min, int max)
		{
			var n = reader.ReadInt32();
			return n >= min && n <= max ? n : throw new InvalidDataException();
		}

		float Number(float min, float max)
		{
			var n = reader.ReadSingle();
			return n >= min && n <= max ? n : throw new InvalidDataException();
		}
	}
}
