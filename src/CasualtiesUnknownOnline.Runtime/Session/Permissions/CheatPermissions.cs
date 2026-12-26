using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Networking;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Permissions;

/// <summary>
/// The host's per-session cheat roster. A grant and the host's member-cheat
/// switch are both required. The host's own permission is implicit. In direct
/// sessions the transport pins each routing id to one verified key until the
/// session ends. Names and save identifiers confer no authority.
/// </summary>
public sealed class CheatPermissions : ISessionReset, IDisposable, IHostCheatPermissionService
{
	private readonly ISessionControl _session;
	private readonly ITransportIdentity _transport;
	private readonly CheatPermissionFileStore _persistence;
	private readonly ILogger<CheatPermissions> _log;
	private readonly object _sync = new();

	/// <summary>The granted ids, sorted, replaced whole on every edit so a reader never sees a half-built list.</summary>
	private ulong[] _granted = [];
	private readonly HashSet<ulong> _whitelisted = [];

	public CheatPermissions(ISessionControl session, ITransportIdentity transport, ILogger<CheatPermissions> log)
		: this(session, transport, new CheatPermissionFileStore(null, NullLogger<CheatPermissionFileStore>.Instance), log)
	{
	}

	public CheatPermissions(
		ISessionControl session,
		ITransportIdentity transport,
		CheatPermissionFileStore persistence,
		ILogger<CheatPermissions> log)
	{
		_session = session;
		_transport = transport;
		_persistence = persistence;
		_log = log;
		_persistence.TryLoad(out var loaded);
		_whitelisted.UnionWith(loaded);
		_session.SessionEnded += ResetSessionState;
		_session.MemberAdded += AutoGrantWhitelisted;
	}

	/// <summary>
	/// Whether this member may run the cheat verbs. The host's own standing is the
	/// online switch and is answered by the verb's own gate, never by this list.
	/// Read per submission at the host's admission seam, so a revoke takes effect on
	/// the next request and leaves the ones already committed alone.
	/// </summary>
	public bool IsGranted(ulong steamId)
	{
		lock (_sync)
		{
			return Array.IndexOf(_granted, steamId) >= 0
				&& (!_transport.IsIpDirect || _transport.VerifiedDirectFingerprint(steamId) is not null);
		}
	}

	/// <summary>The list as an announcement sends it: a snapshot, sorted, never the live array.</summary>
	public IReadOnlyList<ulong> Granted
	{
		get
		{
			lock (_sync)
			{
				return [.. _granted];
			}
		}
	}

	public IReadOnlyCollection<ulong> GrantedPeerIds => Granted;

	public IReadOnlyCollection<ulong> WhitelistedPeerIds
	{
		get
		{
			lock (_sync)
			{
				var copy = new List<ulong>(_whitelisted);
				copy.Sort();
				return copy;
			}
		}
	}

	public bool IsWhitelisted(ulong steamId)
	{
		lock (_sync)
		{
			return _whitelisted.Contains(steamId);
		}
	}

	/// <summary>
	/// Host only: add one member to the roster. Every refusal is a sentence the
	/// operator reads where it typed <c>/op</c>, because the five grounds (no session,
	/// unverified direct identity, the host itself, player 0, incomplete handshake) have five
	/// different remedies. "Already holds" is answered by the command, which
	/// re-announces the roster for exactly that case.
	/// </summary>
	public bool Grant(ulong steamId, out string refusal)
	{
		var granted = TryGrant(steamId, out var answer);
		refusal = answer.Text ?? "";
		return granted;
	}

	internal bool TryGrant(ulong steamId, out ConsoleAnswer refusal)
	{
		if (!CanEdit(steamId, out refusal))
		{
			return false;
		}

		lock (_sync)
		{
			if (Array.IndexOf(_granted, steamId) >= 0)
			{
				refusal = ConsoleAnswer.Refused($"{steamId} already holds the cheat verbs.", "admin.answer.already_granted", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}

			_granted = Sorted([.. _granted, steamId]);
		}

		refusal = ConsoleAnswer.Silent;
		_log.LogInformation("[Cheat] granted the cheat verbs to {SteamId} — the roster now names {Count} member(s).", steamId, Granted.Count);
		return true;
	}

	/// <summary>Host only: remove one member from the roster. Refused by name when it holds no grant.</summary>
	public bool Revoke(ulong steamId, out string refusal)
	{
		var revoked = TryRevoke(steamId, out var answer);
		refusal = answer.Text ?? "";
		return revoked;
	}

	internal bool TryRevoke(ulong steamId, out ConsoleAnswer refusal)
	{
		if (!CanEdit(steamId, out refusal))
		{
			return false;
		}

		lock (_sync)
		{
			if (Array.IndexOf(_granted, steamId) < 0)
			{
				refusal = ConsoleAnswer.Refused($"{steamId} does not hold the cheat verbs.", "admin.answer.not_granted", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}

			var kept = new List<ulong>(_granted.Length - 1);
			foreach (var granted in _granted)
			{
				if (granted != steamId)
				{
					kept.Add(granted);
				}
			}

			_granted = [.. kept];
		}

		refusal = ConsoleAnswer.Silent;
		_log.LogInformation("[Cheat] revoked the cheat verbs from {SteamId} — the roster now names {Count} member(s).", steamId, Granted.Count);
		return true;
	}

	internal bool TryAddToWhitelist(ulong steamId, out ConsoleAnswer refusal)
	{
		if (!CanEdit(steamId, out refusal))
		{
			return false;
		}

		lock (_sync)
		{
			if (_whitelisted.Contains(steamId))
			{
				refusal = ConsoleAnswer.Refused($"{steamId} already has automatic cheat grants enabled.", "admin.answer.already_whitelisted", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}

			_whitelisted.Add(steamId);
			if (!_persistence.Save(_whitelisted))
			{
				_whitelisted.Remove(steamId);
				refusal = ConsoleAnswer.Refused($"Could not enable automatic cheat grants for {steamId}.", "admin.answer.persistence_failed", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}
		}

		refusal = ConsoleAnswer.Silent;
		_log.LogInformation("[Cheat] added {SteamId} to the host-local whitelist.", steamId);
		return true;
	}

	internal bool TryRemoveFromWhitelist(ulong steamId, out ConsoleAnswer refusal)
	{
		if (!CanEdit(steamId, out refusal))
		{
			return false;
		}

		lock (_sync)
		{
			if (!_whitelisted.Remove(steamId))
			{
				refusal = ConsoleAnswer.Refused($"{steamId} does not have automatic cheat grants enabled.", "admin.answer.not_whitelisted", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}

			if (!_persistence.Save(_whitelisted))
			{
				_whitelisted.Add(steamId);
				refusal = ConsoleAnswer.Refused($"Could not disable automatic cheat grants for {steamId}.", "admin.answer.persistence_failed", steamId.ToString(CultureInfo.InvariantCulture));
				return false;
			}
		}

		refusal = ConsoleAnswer.Silent;
		_log.LogInformation("[Cheat] removed {SteamId} from the host-local whitelist.", steamId);
		return true;
	}

	public bool AddToWhitelist(ulong steamId, out string refusal)
	{
		var result = TryAddToWhitelist(steamId, out var answer);
		refusal = answer.Text ?? "";
		return result;
	}

	public bool RemoveFromWhitelist(ulong steamId, out string refusal)
	{
		var result = TryRemoveFromWhitelist(steamId, out var answer);
		refusal = answer.Text ?? "";
		return result;
	}

	public IReadOnlyList<ulong> CaptureSessionGrants()
	{
		lock (_sync)
		{
			return _transport.IsIpDirect ? [] : [.. _granted];
		}
	}

	/// <summary>Build one roster for a new or restored world, including members who joined in the lobby.</summary>
	public void RestoreSessionGrants(IEnumerable<ulong> archivedGrants)
	{
		var direct = _transport.IsIpDirect;
		var grants = new HashSet<ulong>(archivedGrants.Where(id => id != 0));
		if (direct && grants.Count > 0)
		{
			_log.LogInformation("[Cheat] Ignored {Count} archived grants because this session uses direct IP.", grants.Count);
			grants.Clear();
		}

		// Admission and world entry may occur in either order. A saved character never
		// confers access, even if the two transports can identify the same character.
		var eligible = _session.Members.Select(member => member.SteamId).Where(CanManage).ToArray();
		var archivedCount = grants.Count;
		lock (_sync)
		{
			grants.UnionWith(eligible.Where(_whitelisted.Contains));
			_granted = Sorted([.. grants]);
		}

		_log.LogInformation("[Cheat] Applied {Archived} archived grants and {Automatic} additional automatic grants.",
			archivedCount, grants.Count - archivedCount);
	}

	public void ResetForNewRun()
	{
		lock (_sync)
		{
			_granted = [];
		}
	}

	/// <summary>
	/// The session that granted them ended: drop the roster. Logged only when there
	/// was something to drop, because the ordinary end of a session that never used
	/// the verbs stays silent.
	/// </summary>
	public void ResetSessionState()
	{
		lock (_sync)
		{
			if (_granted.Length == 0)
			{
				return;
			}

			_granted = [];
		}

		_log.LogInformation("[Cheat] the session ended — the cheat-permission roster is dropped; the next session starts from nobody.");
	}

	public void Dispose()
	{
		_session.SessionEnded -= ResetSessionState;
		_session.MemberAdded -= AutoGrantWhitelisted;
	}

	private void AutoGrantWhitelisted(ulong steamId)
	{
		if (!CanManage(steamId))
		{
			return;
		}

		lock (_sync)
		{
			if (!_whitelisted.Contains(steamId) || Array.IndexOf(_granted, steamId) >= 0)
			{
				return;
			}

			_granted = Sorted([.. _granted, steamId]);
		}

		_log.LogInformation("[Cheat] automatically granted cheat commands to member {PeerId} on admission.", steamId);
	}

	/// <summary>
	/// The five standings a grant or a revoke may not be made on. The member check is
	/// the session's own presence table (the host is not in it, which is why the host's
	/// case is answered before it), and it must be HANDSHAKEN: a peer still completing
	/// its handshake has no identity this session has admitted yet.
	/// </summary>
	/// <summary>Admin offers an edit only when the same live identity check would allow it.</summary>
	public bool CanManage(ulong steamId) => CanEdit(steamId, out _);

	private bool CanEdit(ulong steamId, out ConsoleAnswer refusal)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			refusal = ConsoleAnswer.Refused("Only the host edits the cheat roster, and only while its session runs.", "admin.answer.host_session");
			return false;
		}

		if (_transport.IsIpDirect && _transport.VerifiedDirectFingerprint(steamId) is null)
		{
			refusal = ConsoleAnswer.Refused("This player's IP-direct identity is not verified. Reconnect before changing permissions.", "admin.answer.ip_direct");
			return false;
		}

		if (steamId == _session.LocalSteamId)
		{
			refusal = ConsoleAnswer.Refused("The host's own cheat permission is the online switch: it is on while the session runs, and the roster does not change it.", "admin.answer.host_implicit");
			return false;
		}

		if (steamId == 0)
		{
			refusal = ConsoleAnswer.Refused("Player 0 is nobody — name a member.", "admin.answer.invalid_zero");
			return false;
		}

		if (!_session.TryGetMember(steamId, out var member) || !member.Handshaken)
		{
			refusal = ConsoleAnswer.Refused($"{steamId} is not a handshaken member of this session.", "admin.answer.not_connected", steamId.ToString(CultureInfo.InvariantCulture));
			return false;
		}

		refusal = ConsoleAnswer.Silent;
		return true;
	}

	private static ulong[] Sorted(ulong[] ids)
	{
		Array.Sort(ids);
		return ids;
	}
}
