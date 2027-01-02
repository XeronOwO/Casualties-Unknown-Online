using System;
using System.Runtime.InteropServices;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Round-trip the native generation state within one supported engine build.
/// The current build uses 16 bytes. The public seed is independent of this layout.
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
