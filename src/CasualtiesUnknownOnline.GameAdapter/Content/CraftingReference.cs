using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>Translate to a game key only after checking the live entry, including injection collisions.</summary>
internal static class CraftingReference
{
	internal static bool TryResolve(string reference, bool liquid, ICraftingQualitySource? source, out string path)
	{
		path = string.Empty;
		if (!ModContentPolicy.TryReference(reference, out var address)
			|| !(liquid ? Liquids.Registry.ContainsKey(address.Path) : Item.GlobalItems.ContainsKey(address.Path)))
		{
			return false;
		}

		if (source != null && source.TryGetInjectedNamespace(address.Path, out var owner))
		{
			if (address.IsBuiltIn || owner != address.Namespace)
			{
				return false;
			}
		}
		else if (!address.IsBuiltIn)
		{
			return false;
		}

		path = address.Path;
		return true;
	}
}
