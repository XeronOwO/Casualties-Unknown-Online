using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>Host-local permanent cheat whitelist. It is keyed only by Steam ID.</summary>
[ProtoContract]
internal sealed class CheatPermissionFile
{
	public const int CurrentVersion = 1;

	[ProtoMember(1)]
	public int Version { get; set; } = CurrentVersion;

	[ProtoMember(2)]
	public List<ulong> WhitelistedSteamIds { get; set; } = [];
}
