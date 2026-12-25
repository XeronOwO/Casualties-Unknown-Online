using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Validate a whole rectangle and snapshot its source before any destination changes.</summary>
internal static class BlockEditPlan
{
	internal const int MaxCells = 4096;

	internal static int CoordinatePairs(string name) => name switch
	{
		"setblock" or "setblockbg" => 1,
		"fill" or "fillbg" => 2,
		"clone" or "clonebg" => 3,
		_ => 0,
	};

	internal static IReadOnlyList<string> Modes(int pairs) => pairs switch
	{
		1 => ["replace", "keep"],
		2 => ["replace", "keep", "outline", "hollow"],
		3 => ["replace", "masked"],
		_ => [],
	};

	internal static bool TryCreate(string name, IReadOnlyList<string> args, NetVector2 origin,
		WorldCoordinates grid, ICommandBlockAccess blocks, ushort tile,
		out List<DamagedBlock> changes, out bool tooLarge)
	{
		changes = [];
		tooLarge = false;
		var pairs = CoordinatePairs(name);
		var required = pairs == 3 ? 7 : 2 * pairs + 2;
		var mode = args.Count == required ? "replace" : args.Count == required + 1 ? args[^1] : "";
		if (pairs == 0 || !Modes(pairs).Contains(mode) || !Read(1, out var start))
		{
			return false;
		}

		var end = start;
		if (pairs >= 2 && !Read(3, out end))
		{
			return false;
		}

		var x = Math.Min(start.X, end.X);
		var y = Math.Min(start.Y, end.Y);
		var width = Math.Abs(start.X - end.X) + 1;
		var height = Math.Abs(start.Y - end.Y) + 1;
		if ((long)width * height > MaxCells)
		{
			tooLarge = true;
			return false;
		}

		var destination = (X: x, Y: y);
		if (pairs == 3 && (!Read(5, out destination)
			|| destination.X > grid.Width - width || destination.Y > grid.Height - height))
		{
			return false;
		}

		var background = name.EndsWith("bg", StringComparison.Ordinal);
		for (var dy = 0; dy < height; dy++)
		{
			for (var dx = 0; dx < width; dx++)
			{
				var block = pairs == 3 ? blocks.Read(x + dx, y + dy, background) : tile;
				var col = destination.X + dx;
				var row = destination.Y + dy;
				var previous = blocks.Read(col, row, background);
				var interior = dx > 0 && dy > 0 && dx < width - 1 && dy < height - 1;
				if ((mode == "outline" && interior) || (mode == "keep" && previous != 0)
					|| (mode == "masked" && block == 0))
				{
					continue;
				}

				if (mode == "hollow" && interior)
				{
					block = 0;
				}

				if (previous != block)
				{
					changes.Add(new DamagedBlock(col, row, block, Background: background));
				}
			}
		}

		return true;

		bool Read(int index, out (int X, int Y) cell)
		{
			cell = default;
			return WorldCoordinates.TryAxis(args[index], origin.X, out var px)
				&& WorldCoordinates.TryAxis(args[index + 1], origin.Y, out var py)
				&& grid.TryCell(new NetVector2(px, py), out cell);
		}
	}
}
