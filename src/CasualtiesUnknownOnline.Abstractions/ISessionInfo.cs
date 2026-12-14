using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// A read-only session snapshot. Read <see cref="IModContext.Session"/> again
/// for current state. Commands and completions retain their own snapshot.
/// </summary>
public interface ISessionInfo
{
	bool IsHost { get; }

	bool SessionActive { get; }

	ulong LocalSteamId { get; }

	ulong HostSteamId { get; }

	/// <summary>
	/// The peer member set (the local peer is <see cref="LocalSteamId"/>, not
	/// listed here) — the same semantics as the session's broadcast fan-out.
	/// </summary>
	IReadOnlyList<ulong> MemberSteamIds { get; }
}
