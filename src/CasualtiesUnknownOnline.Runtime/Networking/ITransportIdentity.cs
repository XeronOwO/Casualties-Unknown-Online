namespace CasualtiesUnknownOnline.Runtime.Networking;

public interface ITransportIdentity
{
	bool IsIpDirect { get; }
	ulong LocalPeerId { get; }
	string LocalDisplayName { get; }

	/// <summary>The verified public-key fingerprint of a live direct connection, never a save identifier.</summary>
	string? VerifiedDirectFingerprint(ulong peerId);

	/// <summary>Trusted owner keys for this peer, in preferred save order.</summary>
	string[] CharacterOwners(ulong peerId);
}
