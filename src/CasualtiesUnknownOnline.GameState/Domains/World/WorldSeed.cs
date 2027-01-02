using System;
using System.Globalization;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>Public replay identity. A season chooses starting objects without rerolling the terrain.</summary>
public readonly record struct WorldSeed(uint Number, byte Season, int Version = WorldSeed.CurrentVersion)
{
	public const int CurrentVersion = 1;

	public bool Supported => Version == CurrentVersion && Season <= 2;

	public override string ToString() => FormattableString.Invariant($"CUO{Version}-{Season}-{Number}");

	/// <summary>An empty field requests a new number. An explicit zero is a valid seed.</summary>
	public static bool TryParse(string? input, byte season, out WorldSeed? result)
	{
		result = null;
		var text = input?.Trim() ?? "";
		if (text.Length == 0)
		{
			return true;
		}
		var parts = text.Split('-');
		if (parts.Length == 3 && parts[0].Equals("CUO" + CurrentVersion.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
			&& byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var savedSeason))
		{
			season = savedSeason;
			text = parts[2];
		}
		if (season > 2 || !uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
		{
			return false;
		}
		result = new WorldSeed(number, season);
		return true;
	}

	/// <summary>Seed for one native generation pass. Pass tags are stable numeric IDs, independent of call order.</summary>
	public int Stream(int cycle, byte depth, uint pass)
	{
		var layer = Mix(Mix(unchecked((uint)cycle) ^ 0x4c4f4f50U) ^ depth);
		return unchecked((int)Mix(Number ^ layer ^ Mix(pass ^ 0x50415353U)));
	}

	/// <summary>Each kind of delayed draw has its own stream at a placement, even for stacked copies.</summary>
	public static int PlacementStream(int stream, int x, int y, uint copy)
	{
		unchecked
		{
			var cell = Mix(Mix((uint)stream ^ (uint)x) ^ (uint)y);
			return (int)Mix(cell ^ copy);
		}
	}

	// Integer avalanche for game seeds. Explicit overflow keeps checked builds identical.
	private static uint Mix(uint value)
	{
		unchecked
		{
			value = (value ^ (value >> 16)) * 0x7feb352dU;
			value = (value ^ (value >> 15)) * 0x846ca68bU;
			return value ^ (value >> 16);
		}
	}
}
