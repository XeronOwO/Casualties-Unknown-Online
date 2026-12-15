using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The game's partial block damage table
/// (<c>WorldGeneration.world.blockDamages</c>): the live list the game breaks
/// blocks from and draws the crack sprite for. It is the ONLY partial-damage
/// table there is — CUO kept a second one (<c>BlockDamageRegistry</c>, cap 256,
/// refusing new cells when full) until the two bounded sets were found to drift
/// apart, and that registry was DELETED rather than taught this list's eviction.
/// This list is capped by the game itself (128 entries,
/// <c>WorldGeneration.cs:732-737</c>) and can hold damage CUO's report hooks never
/// observed (the direct <c>DamageBlock(Vector2Int)</c> callers — footstep
/// crushing, the spider burrow — are not hooked), which is why the late-joiner
/// snapshot READS this list at send time instead of mirroring it.
///
/// Both live paths go through this one implementation: the late-joiner snapshot
/// apply on the RECEIVING side (<see cref="BlockBreakSync"/>) and the save
/// restore (<see cref="NativeWorldFacts"/>). Rows are applied ABSOLUTE per cell
/// (latest write wins). The host supplies the surviving material because the
/// generated layer can differ at an otherwise untouched cell after Continue.
///
/// The crack-sprite refresh is the CALLER's (an engine call that creates a
/// GameObject; the table write itself is pure data), which is also what keeps
/// this helper verifiable without a running game.
/// </summary>
internal static class GameBlockDamageTable
{
	/// <summary>The game's own cap (WorldGeneration.cs:732-737). A restored set larger than this cannot be held by the game's list.</summary>
	internal const int Cap = 128;

	/// <summary>One apply's account: the entries the list holds now, and how many rows the validation or the cap refused.</summary>
	internal readonly record struct ApplyResult(IReadOnlyList<BlockDamage> Written, int Refused)
	{
		/// <summary>Rows this apply wrote (created or updated).</summary>
		internal int Applied => Written.Count;
	}

	/// <summary>What one row does against the state read from the live world.</summary>
	internal enum Verdict
	{
		/// <summary>The row lands: a new list entry, or an absolute update of the existing one.</summary>
		Apply,

		/// <summary>The cell is air — a broken block's partial damage is carried by the block-state rows, never by a damage row.</summary>
		RefuseAir,

		/// <summary>The damage is negative or at/over the surviving block's health.</summary>
		RefuseRange,

		/// <summary>The list is at the game's own cap and this cell is not in it yet.</summary>
		RefuseCap,
	}

	/// <summary>
	/// The per-row decision, pure: every input comes from the live world or the
	/// list, so the rules are verifiable without a running game (the world READS
	/// themselves are the adapter's boundary — <c>GetBlock</c> uses a
	/// netstandard-2.1 API the test host does not have).
	/// </summary>
	internal static Verdict Decide(float damage, ushort currentBlock, float blockHealth, bool alreadyTracked, int trackedCount)
	{
		if (currentBlock == 0)
		{
			return Verdict.RefuseAir;
		}

		// DamageBlock can create a zero-damage entry, including its first crack sprite.
		if (!float.IsFinite(damage) || !float.IsFinite(blockHealth) || damage < 0f || damage >= blockHealth)
		{
			return Verdict.RefuseRange;
		}

		return alreadyTracked || trackedCount < Cap ? Verdict.Apply : Verdict.RefuseCap;
	}

	/// <summary>Read the material and the crack from the same live world, in native eviction order.</summary>
	internal static List<BlockDamageEntryMsg> Capture(WorldGeneration world)
	{
		var entries = new List<BlockDamageEntryMsg>(world.blockDamages.Count);
		if (world.blockDamages.Count == 0)
		{
			return entries;
		}

		var blocks = HarmonyTraverse.ReadWorldBlocks(world)
			?? throw new InvalidOperationException("The live block grid is unavailable while capturing cracks.");
		foreach (var damage in world.blockDamages)
		{
			var pos = damage.pos;
			if ((uint)pos.x >= blocks.GetLength(0) || (uint)pos.y >= blocks.GetLength(1) || blocks[pos.x, pos.y] == 0)
			{
				continue;
			}

			entries.Add(new BlockDamageEntryMsg { X = pos.x, Y = pos.y, Damage = damage.damage, Block = blocks[pos.x, pos.y] });
		}

		return entries;
	}

	/// <summary>
	/// Apply damage rows to the game's list, absolute per cell. Returns every
	/// entry the call wrote so the caller can refresh its crack sprite, plus the
	/// rows that were refused — by this table's own rule (air, range, cap), and by
	/// a row whose engine call THREW (the rows run one at a time, so a throwing row
	/// cannot cost the rows behind it).
	/// </summary>
	internal static ApplyResult Apply(
		WorldGeneration world,
		IReadOnlyList<BlockDamageEntryMsg> entries,
		string origin,
		ILogger log)
	{
		var written = new List<BlockDamage>(entries.Count);
		var refused = 0;
		var thrown = ContainedRowLoop.RunContained(
			entries,
			entry =>
			{
				var cell = new Vector2Int(entry.X, entry.Y);
				var block = entry.Block;
				if ((uint)cell.x >= world.width || (uint)cell.y >= world.height || block >= world.tiles.Length
					|| (block != 0 && world.tiles[block] == null)) // Unity object — ==
				{
					refused++;
					log.LogWarning("{Origin}: no usable cell or material for block {Block} at ({X},{Y}).", origin, block, cell.x, cell.y);
					return;
				}

				var existing = world.GetBlockDamage(cell);
				var blockHealth = block == 0 ? 0f : world.GetBlockInfo(block).health;

				var verdict = Decide(entry.Damage, block, blockHealth, existing is not null, world.blockDamages.Count);
				if (verdict != Verdict.Apply)
				{
					refused++;
					LogRefusal(log, origin, verdict, entry, cell, blockHealth);
					return;
				}

				if (world.GetBlock(cell) != block)
				{
					using var remote = CallContext.Enter(CallContext.Origin.RemoteApply);
					using var snapshot = CallContext.Enter(CallContext.Origin.WorldSnapshot);
					world.SetBlock(cell, block);
					if (world.GetBlock(cell) != block)
					{
						refused++;
						return;
					}
				}

				if (existing is null)
				{
					existing = new BlockDamage { pos = cell, damage = entry.Damage };
					world.blockDamages.Add(existing);
				}
				else
				{
					existing.damage = entry.Damage;
				}

				written.Add(existing);
			},
			entry => $"({entry.X},{entry.Y})",
			log,
			"Partial-damage");

		// A row whose engine call threw is a refusal too: it is neither written nor lost
		// quietly, and the containment is what keeps it from costing the rows behind it.
		return new ApplyResult(written, refused + thrown);
	}

	private static void LogRefusal(ILogger log, string origin, Verdict verdict, BlockDamageEntryMsg entry, Vector2Int cell, float blockHealth)
	{
		switch (verdict)
		{
			case Verdict.RefuseAir:
				// Expected, not an anomaly: a broken cell's partial damage is owned
				// by the block-state rows, and the game's list never carried one for
				// air. Debug keeps it observable without turning a 60 s snapshot into
				// per-row warning spam (the old inline loop skipped air silently).
				log.LogDebug("{Origin}: partial damage at ({X},{Y}) is not applied — the cell is air (the block-state rows own broken cells).",
					origin, cell.x, cell.y);
				return;
			case Verdict.RefuseRange:
				log.LogWarning("{Origin}: partial damage {Damage} at ({X},{Y}) is outside a surviving block's range ({Health} hp) — not applied.",
					origin, entry.Damage, cell.x, cell.y, blockHealth);
				return;
			default:
				log.LogWarning("{Origin}: partial damage at ({X},{Y}) is not applied — the game's {Cap}-entry blockDamages list is full.",
					origin, cell.x, cell.y, Cap);
				return;
		}
	}
}
