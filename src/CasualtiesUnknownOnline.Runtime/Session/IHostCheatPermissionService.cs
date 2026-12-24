using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>Host-local cheat authorization with session and permanent layers.</summary>
public interface IHostCheatPermissionService
{
	IReadOnlyCollection<ulong> GrantedPeerIds { get; }
	IReadOnlyCollection<ulong> WhitelistedPeerIds { get; }
	bool CanManage(ulong steamId);
	bool IsGranted(ulong steamId);
	bool IsWhitelisted(ulong steamId);
	bool Grant(ulong steamId, out string refusal);
	bool Revoke(ulong steamId, out string refusal);
	bool AddToWhitelist(ulong steamId, out string refusal);
	bool RemoveFromWhitelist(ulong steamId, out string refusal);
	IReadOnlyList<ulong> CaptureSessionGrants();
	void RestoreSessionGrants(IEnumerable<ulong> steamIds, bool fromIpDirect);
	void ResetForNewRun();
	void AutoGrantWhitelistedMembers(IEnumerable<ulong> steamIds);
}
