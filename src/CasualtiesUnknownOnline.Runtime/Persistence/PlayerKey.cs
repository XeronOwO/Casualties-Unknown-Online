using System;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>A character belongs to an authenticated account or a full public-key fingerprint.</summary>
public static class PlayerKey
{
	public const string SteamPrefix = "steam-";
	private const string DirectPrefix = "key-";

	public static string ForSteam(ulong steamId64) =>
		SteamPrefix + steamId64.ToString(CultureInfo.InvariantCulture);

	internal static string ForDirect(string fingerprint) => DirectPrefix + fingerprint;

	internal static bool IsValid(string key)
	{
		if (key.StartsWith(SteamPrefix, StringComparison.Ordinal))
		{
			return ulong.TryParse(key.Substring(SteamPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
				&& id != 0 && key == ForSteam(id);
		}

		if (key.Length != DirectPrefix.Length + 64 || !key.StartsWith(DirectPrefix, StringComparison.Ordinal))
		{
			return false;
		}

		foreach (var digit in key.AsSpan(DirectPrefix.Length))
		{
			if (digit is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
			{
				return false;
			}
		}

		return true;
	}
}
