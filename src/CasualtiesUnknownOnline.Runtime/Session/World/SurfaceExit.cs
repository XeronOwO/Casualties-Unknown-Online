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

	internal RunEnding Choose(RunEnding native)
	{
		if (native != RunEnding.SurfaceBreach || session.Role != SessionRole.Host || !session.SessionActive)
		{
			return native;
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
			if (root.Kind == ItemLocationKind.Carried && IsLivingMember(root.Owner.Value))
			{
				return RunEnding.Merc;
			}
		}
		return native;
	}

	private bool IsLivingMember(ulong holder)
	{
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
