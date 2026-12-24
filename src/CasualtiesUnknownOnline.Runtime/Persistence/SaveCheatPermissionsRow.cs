using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Session cheat grants captured in a world cut. The host-local whitelist is never written here.</summary>
public sealed class SaveCheatPermissionsRow
{
	public int SchemaVersion { get; set; } = 1;

	public List<ulong> GrantedSteamIds { get; set; } = [];
}
