using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// What a destroyed block may drop — the tables the host bounds a member's break
/// report against (<see cref="DropBoundPolicy"/>). There are two, and they
/// are different KINDS of table:
/// <list type="bullet">
/// <item>the game's own, which is CODE: <c>WorldGeneration.DamageBlock</c>'s
/// loot switch (<c>WorldGeneration.cs:877-963</c> on build 27388784),
/// one arm per block id, mirrored here with the ids it names and the condition
/// window each arm rolls when it rolls one;</item>
/// <item>a CUO custom tile's, which is AUTHORED DATA:
/// <see cref="IModTileDefinition.Drops"/>, the entries
/// <c>GameAdapterTileContentProvider.TrySpawnDrops</c> rolls for a custom tile
/// index (36 and up — vanilla ids stop at 35).</item>
/// </list>
/// <para>
/// Only inventory items belong here. Block 7 can create a GroundGlass building
/// and block 27 can place water. Neither can authorize an item claim.
/// </para>
/// </summary>
internal static class GameBlockDropTable
{
	private static readonly IReadOnlyList<DropBound> NoDrops = [];

	private static readonly IReadOnlyList<DropBound> ScrapMetalLowCondition = [new(["scrapmetal"], 0.05f, 0.2f)];

	private static readonly IReadOnlyList<DropBound> ScrapMetalHighCondition = [new(["scrapmetal"], 0.5f, 1f)];

	private static readonly IReadOnlyList<DropBound> PlasticChunk = [new(["plasticchunk"])];

	private static readonly IReadOnlyList<DropBound> Wood = [new(["woodscraps"])];

	private static readonly IReadOnlyList<DropBound> Foliage = [new(["foliage"], 0.5f, 1f)];

	private static readonly IReadOnlyList<DropBound> RawCopper = [new(["rawcopper"])];

	private static readonly IReadOnlyList<DropBound> IlmeniteChunk = [new(["ilmenitechunk"])];

	/// <summary>The game's own loot switch, block id for block id.</summary>
	internal static IReadOnlyList<DropBound> ForVanilla(ushort block) => block switch
	{
		3 => ScrapMetalLowCondition,
		6 or 10 => ScrapMetalHighCondition,
		8 or 9 => PlasticChunk,
		11 or 24 => Wood,
		25 => Foliage,
		34 => RawCopper,
		35 => IlmeniteChunk,
		_ => NoDrops,
	};

	/// <summary>
	/// A custom tile's authored drops, in the shape its own spawner produces
	/// them: an entry the spawner always skips (a non-positive chance, an empty
	/// id) contributes no row, because it can never create an item, and the
	/// condition window is the spawner's own clamping
	/// (<c>Clamp(Random.Range(0f, 1f), Clamp01(MinCondition), Max(Clamp01(MinCondition), Clamp01(MaxCondition)))</c>)
	/// so the bound matches what the author's declaration can actually produce.
	/// </summary>
	internal static IReadOnlyList<DropBound> ForTile(IModTileDefinition definition)
	{
		var drops = ModDeclarationCollections.OrEmpty(definition.Drops);
		if (drops.Count == 0)
		{
			return NoDrops;
		}

		var bounds = new List<DropBound>(drops.Count);
		foreach (var drop in drops)
		{
			if (drop is null || string.IsNullOrWhiteSpace(drop.ItemId) || Mathf.Clamp01(drop.Chance) <= 0f)
			{
				continue;
			}

			var min = Mathf.Clamp01(drop.MinCondition);
			var max = Mathf.Max(min, Mathf.Clamp01(drop.MaxCondition));
			bounds.Add(new DropBound([drop.ItemId], min, max));
		}

		return bounds;
	}
}
