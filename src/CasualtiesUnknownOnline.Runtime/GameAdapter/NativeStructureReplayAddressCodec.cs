using System;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal static class NativeStructureReplayAddressCodec
{
	private const string Prefix = "cuo-structure-child/";

	internal static bool IsAddress(string? value) => TryParse(value, out _);

	internal static string Format(string resourcePath, int childIndex) =>
		Prefix + resourcePath + "#" + childIndex.ToString(CultureInfo.InvariantCulture);

	internal static bool TryParse(string? value, out NativeStructureReplayAddress address)
	{
		address = default;
		if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal))
		{
			return false;
		}

		var separator = value.LastIndexOf('#');
		if (separator <= Prefix.Length || separator == value.Length - 1
			|| !int.TryParse(value.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var childIndex)
			|| childIndex < 0)
		{
			return false;
		}

		address = new NativeStructureReplayAddress(value.Substring(Prefix.Length, separator - Prefix.Length), childIndex);
		return true;
	}
}
