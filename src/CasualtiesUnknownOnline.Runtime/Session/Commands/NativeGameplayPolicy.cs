using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Only owner and shared layer actions may be delivered to another game instance.</summary>
internal static class NativeGameplayPolicy
{
	internal static int PositionIndex(string command) => command switch
	{
		"spawn" or "spawncategory" or "spawncharacter" => 2,
		"explode" or "floodfill" => 1,
		_ => 0,
	};

	internal static string Coordinates(NetVector2 point) =>
		WorldCoordinates.Exact(point.X) + "," + WorldCoordinates.Exact(point.Y);

	internal static bool Point(string token, out NetVector2 point)
	{
		point = default;
		var pair = token.Split(',');
		if (pair.Length != 2 || !Number(pair[0], out var x) || !Number(pair[1], out var y))
		{
			return false;
		}

		point = new NetVector2(x, y);
		return true;
	}

	internal static bool Position(string token, NetVector2 origin, WorldCoordinates grid, out NetVector2 point)
	{
		point = origin;
		return (token == "player" || Point(token, out point)) && grid.TryCell(point, out _);
	}

	private static bool Number(string text, out float value) =>
		float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

	internal static bool Condition(string text, out float value) => Number(text, out value) && value is >= 0f and <= 1f;

	internal static bool Index(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out _);

	internal static bool ExplosionArguments(IReadOnlyList<string> args)
	{
		for (var index = 2; index < args.Count; index++)
		{
			if (index is 2 or 3 or 9)
			{
				var range = args[index].Split('-');
				if (range.Length != 2 || !Number(range[0], out var min) || !Number(range[1], out var max) || min > max)
				{
					return false;
				}
			}
			else if (index == 14 ? string.IsNullOrWhiteSpace(args[index]) : !Number(args[index], out _))
			{
				return false;
			}
		}

		return true;
	}

	internal static bool HasTarget(string command, IReadOnlyList<string> args, IReadOnlyList<CommandSelectorResolver.Target> players)
	{
		var token = args[1];
		return command switch
		{
			"talk" => args.Count > 2 && (token.StartsWith("@", StringComparison.Ordinal)
				|| players.Any(p => token == p.SteamId.ToString(CultureInfo.InvariantCulture)
					|| p.DisplayName is { } name && CommandMemberTargets.SameName(name, CommandLineTokenizer.Unquote(token)))),
			"locate" => args.Count > 3 || (args.Count == 3 && !Index(args[2])),
			"amputate" or "reattach" => args.Count == 3,
			"addxp" or "addliquid" or "setbodyfield" => args.Count == 4,
			"setlimbfield" => args.Count == 5,
			_ => args.Count == 2,
		};
	}

	internal static bool ValidOwnerAction(string name, IReadOnlyList<string> args)
	{
		if (!ModCommandPolicy.AreArgumentsValid(args) || args.Any(string.IsNullOrWhiteSpace))
		{
			return false;
		}

		return name switch
		{
			"coagulate" or "resetskills" or "starterkit" or "fullbright" => args.Count == 0,
			"talk" or "amputate" or "reattach" => args.Count == 1,
			"locate" => args.Count == 1 || (args.Count == 2 && Index(args[1])),
			"addxp" => args.Count == 2 && args[0] is "str" or "res" or "int" && Number(args[1], out var xp) && xp >= 0f,
			"addliquid" => args.Count == 2 && Number(args[1], out _),
			"setbodyfield" or "setlimbfield" => args.Count == (name == "setbodyfield" ? 2 : 3)
				&& (bool.TryParse(args[^1], out _) || Number(args[^1], out _)),
			_ => false,
		};
	}

	internal static bool ValidInstruction(string name, IReadOnlyList<string> args) =>
		ModCommandPolicy.AreArgumentsValid(args) && name switch
		{
			"applylayermodifier" => args.Count == 1 && Index(args[0]),
			"spawncharacter" => args.Count == 2 && args[0] is "0" or "1" or "2" && Point(args[1], out _),
			_ => ValidOwnerAction(name, args),
		};
}
