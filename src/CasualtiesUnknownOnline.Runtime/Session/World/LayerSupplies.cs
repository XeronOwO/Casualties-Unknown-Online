using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Count one supply per participant at a guaranteed site. A loose item of the same type is never a site.</summary>
internal static class LayerSupplies
{
	internal static int CopiesPerSite(bool active, ulong local, IEnumerable<MemberPresenceTable.MemberPresence> members)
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

	internal static bool IsLabDose(int depth, string id) => depth == 11 && id == "saline";

	internal static bool CanStack(int depth, string id) => IsSiteChip(depth, id) || IsLabDose(depth, id);

	internal static bool IsSiteChip(int depth, string id) => (depth, id) is
		(1, "regenerationchip") or (2, "capacitorchip") or (3, "swapchip") or
		(4, "rejuvenationchip") or (6, "aichip") or (8, "kineticchip");
}
