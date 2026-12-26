using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Only the six guaranteed sites scale. Ordinary loot and incidental sites keep the native count.</summary>
internal static class MercenarySupplies
{
	internal static int ChipsPerSite(bool active, ulong local, IEnumerable<MemberPresenceTable.MemberPresence> members)
	{
		if (!active)
		{
			return 1;
		}

		var participants = new HashSet<ulong> { local };
		foreach (var member in members)
		{
			if (member.SteamId != 0 && member.Handshaken && (member.InWorld || member.AwaitingWorldEntry))
			{
				participants.Add(member.SteamId);
			}
		}

		return participants.Count;
	}

	internal static bool IsSiteChip(int depth, string id) => (depth, id) is
		(1, "regenerationchip") or (2, "capacitorchip") or (3, "swapchip") or
		(4, "rejuvenationchip") or (6, "aichip") or (8, "kineticchip");
}
