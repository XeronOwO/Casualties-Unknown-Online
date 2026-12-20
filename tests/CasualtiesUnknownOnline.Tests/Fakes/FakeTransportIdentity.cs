using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;

namespace CasualtiesUnknownOnline.Tests.Fakes;

internal sealed class FakeTransportIdentity : ITransportIdentity
{
	public bool IsIpDirect { get; set; }
	public ulong LocalPeerId { get; set; }
	public string LocalDisplayName { get; set; } = "";
	public Dictionary<ulong, string[]> Owners { get; } = [];

	public string? VerifiedDirectFingerprint(ulong peerId) => null;

	public string[] CharacterOwners(ulong peerId) =>
		Owners.TryGetValue(peerId, out var keys) ? keys :
		IsIpDirect ? [PlayerKey.ForDirect(peerId.ToString("x64"))] : [PlayerKey.ForSteam(peerId)];
}
