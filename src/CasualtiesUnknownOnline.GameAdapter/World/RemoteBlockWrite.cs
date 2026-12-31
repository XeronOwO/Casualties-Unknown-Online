using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Applies a RECEIVED block write to this world — the one place the adapter turns
/// the pure <see cref="RemoteBreakPresentation"/> route into the game's own
/// calls, so both receive paths (a relayed air write and an accepted break whose
/// cell still stands) present a break the same way.
///
/// A damage-driven break goes through <c>WorldGeneration.DamageBlock</c> rather
/// than a raw <c>SetBlock</c>: this side's block still stands, and that roll is
/// what plays the block's own hit and step sounds, spawns its break particles and
/// writes the air itself — the very presentation the side that computed the break
/// already had. The roll's damage is the locally derived lethal remainder, never
/// the received number (see <see cref="RemoteBreakPresentation.LethalDamage"/>),
/// and it runs under the caller's REMOTE-APPLY scope, so the local report hooks
/// stay silent and <c>ignoreLoot</c> keeps the drops to the break report that
/// carries them. Every other write stays a raw write: a placement, an
/// earthquake/environment break, a snapshot row and a correction never invent a
/// sound their source did not play.
///
/// A matching reply returns false. The channel has already acknowledged the
/// report. Repeating SetBlock would refresh the entire chunk and invoke its
/// support listeners again, even if every tile was already correct.
/// </summary>
internal static class RemoteBlockWrite
{
	internal static bool Apply(WorldGeneration world, Vector2Int cell, ushort block, bool playerBreak, ILogger log)
	{
		var standing = world.GetBlock(cell);
		var route = RemoteBreakPresentation.Route(playerBreak, block, standing);
		if (route == RemoteBreakPresentation.Action.Unchanged)
		{
			if (playerBreak && block == 0)
			{
				log.LogDebug("[BlockBreak] a relayed break at ({X},{Y}) found the cell already air. Skipped the duplicate write.", cell.x, cell.y);
			}

			return false;
		}

		if (route == RemoteBreakPresentation.Action.WriteOnly)
		{
			world.SetBlock(cell, block);
			return true;
		}

		var health = world.GetBlockInfo(standing).health;
		var currentDamage = world.GetBlockDamage(cell)?.damage ?? 0f;
		log.LogDebug("[BlockBreak] presenting a relayed break at ({X},{Y}): the block goes through the game's own damage roll, so its hit/step sounds and its break particles play here.", cell.x, cell.y);
		world.DamageBlock(cell, RemoteBreakPresentation.LethalDamage(health, currentDamage), true, false, true);
		return true;
	}
}
