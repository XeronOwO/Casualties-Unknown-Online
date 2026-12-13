using System;
using System.Runtime.InteropServices;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Binary serialization of UnityEngine.Random.State. The struct is a sequential
/// fixed-buffer blob (256 uints + index), so a raw memory copy round-trips it —
/// the same trick KrokMP uses (SerializableRandomState + memcpy). Size is taken
/// from Marshal at runtime instead of hardcoding the layout.
/// </summary>
internal static class RandomStateSerializer
{
	private static readonly int Size = Marshal.SizeOf(typeof(Random.State));

	internal static bool IsValid(byte[] bytes) => bytes.Length == Size;

	public static byte[] Serialize(Random.State state)
	{
		var bytes = new byte[Size];
		unsafe
		{
			fixed (byte* p = bytes)
			{
				*(Random.State*)p = state;
			}
		}
		return bytes;
	}

	public static Random.State Deserialize(byte[] bytes)
	{
		if (!IsValid(bytes))
		{
			throw new ArgumentException($"Random.State size mismatch: expected {Size}, got {bytes.Length}.");
		}

		unsafe
		{
			fixed (byte* p = bytes)
			{
				return *(Random.State*)p;
			}
		}
	}
}
