using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// Captures one consistent view for a mod read, command invocation or completion.
/// </summary>
internal static class ModSessionSnapshot
{
	public static ISessionInfo Capture(ISessionControl session) => new Snapshot(
		session.Role == SessionRole.Host,
		session.SessionActive,
		session.LocalSteamId,
		session.HostSteamId,
		[.. session.Members.Select(m => m.SteamId)]);

	private sealed class Snapshot(bool isHost, bool active, ulong local, ulong host, ulong[] members) : ISessionInfo
	{
		private readonly ulong[] _members = members;

		public bool IsHost { get; } = isHost;

		public bool SessionActive { get; } = active;

		public ulong LocalSteamId { get; } = local;

		public ulong HostSteamId { get; } = host;

		public IReadOnlyList<ulong> MemberSteamIds => _members;
	}
}
