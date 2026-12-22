using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>The host samples the party once when the native surface exit opens.</summary>
internal sealed class SurfaceExit(ISessionControl session, IEntitySyncControl entities, RemoteVitalsService vitals, ItemKernelAuthority kernel)
{
	internal bool LivingMemberReached(float exitY)
	{
		foreach (var id in session.InWorldRemoteSteamIds())
		{
			if (entities.GetRemotePlayer(id) is { StateReceivedMs: not int.MinValue, Alive: true } player && player.Position.Y > exitY)
			{
				return true;
			}
		}
		return false;
	}

	internal RunEnding Choose(RunEnding native) => MercenaryEndingPlayers(native).Count == 0
		? RunEnding.SurfaceBreach
		: RunEnding.Merc;

	internal IReadOnlyList<ulong> MercenaryEndingPlayers(RunEnding native)
	{
		var solo = session.Role == SessionRole.None && !session.SessionActive;
		var host = session.Role == SessionRole.Host && session.SessionActive;
		if (!solo && !host)
		{
			return [];
		}

		var players = new SortedSet<ulong>();
		// The native trigger is a live host-body inventory check. In solo it is
		// the only source needed. In a session it also identifies the host row.
		if (native == RunEnding.Merc && session.LocalSteamId != 0)
		{
			players.Add(session.LocalSteamId);
		}

		if (!host)
		{
			return [.. players];
		}

		var items = kernel.QueryItems();
		foreach (var item in items.Values)
		{
			if (item.Identity.DefinitionId != "mercscarf")
			{
				continue;
			}

			// Body.FindByIdThorough looks inside each held or worn root exactly once.
			var root = item.Location;
			if (root.Kind == ItemLocationKind.Contained && items.TryGetValue(root.ParentItemId, out var parent))
			{
				root = parent.Location;
			}
			if (root.Kind == ItemLocationKind.Carried && IsLivingMember(root.Owner.Value, native))
			{
				players.Add(root.Owner.Value);
			}
		}
		return [.. players];
	}

	private bool IsLivingMember(ulong holder, RunEnding native)
	{
		if (holder == session.LocalSteamId)
		{
			return native == RunEnding.Merc;
		}

		foreach (var id in session.InWorldRemoteSteamIds())
		{
			if (id == holder)
			{
				return entities.GetRemotePlayer(id) is { StateReceivedMs: not int.MinValue } player
					? player.Alive
					: vitals.TryGet(id, out var snapshot) && snapshot.Alive;
			}
		}
		return false;
	}
}
