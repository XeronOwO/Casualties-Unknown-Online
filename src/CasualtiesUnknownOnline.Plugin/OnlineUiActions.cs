using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The Online UI action forwards. Keeping the player-interaction/admin button
/// paths out of <see cref="Plugin"/> keeps the BepInEx lifecycle facade focused
/// on loading, hotkeys and Unity callbacks, and gives the action surface a
/// single small owner that only depends on the narrow control interfaces.
/// </summary>
internal sealed class OnlineUiActions(
	SessionService session,
	IHostBanService hostBan,
	IHostCheatPermissionService hostCheat,
	ICheatPermissionAnnouncement cheatAnnouncement,
	IPlayerInteractionControl playerInteraction,
	IRemoteInventoryPresentation? remoteInventory,
	IRemoteMedicalPresentation? remoteMedical,
	ITraderRecruitRequest? traderRecruit,
	ISpectatorControl? spectator)
{
	private readonly SessionService _session = session;
	private readonly IHostBanService _hostBan = hostBan;
	private readonly IHostCheatPermissionService _hostCheat = hostCheat;
	private readonly ICheatPermissionAnnouncement _cheatAnnouncement = cheatAnnouncement;
	private readonly IPlayerInteractionControl _playerInteraction = playerInteraction;
	private readonly IRemoteInventoryPresentation? _remoteInventory = remoteInventory;
	private readonly IRemoteMedicalPresentation? _remoteMedical = remoteMedical;
	private readonly ITraderRecruitRequest? _traderRecruit = traderRecruit;
	private readonly ISpectatorControl? _spectator = spectator;

	public bool StopWatchingFromUi()
	{
		if (_spectator is not { } spectator || !spectator.IsWatching)
		{
			// The camera's own StopWatching is a no-op when nothing is watched, so answering "true" here would
			// be the one forwarder in this file whose answer carries no information.
			return false;
		}

		spectator.StopWatching();
		return true;
	}

	public bool CycleWatchFromUi(int direction) =>
		_spectator is { CanWatch: true } spectator
		&& SpectatorTargets.TryCycle(((ISessionControl)_session).InWorldRemoteSteamIds(),
			spectator.WatchingSteamId, direction, spectator.TryWatch);

	/// <summary>Toggle the current view through the same checks as the hotkey and console.</summary>
	public bool ToggleFreeFlyFromUi() =>
		_spectator is { IsWatching: true } spectator && spectator.TrySetFreeFly(!spectator.IsFreeFly);

	public bool TakeItemFromRemote(ulong ownerSteamId, ulong itemInstanceId)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		_playerInteraction.SendTakeRequest(ownerSteamId, itemInstanceId);
		return true;
	}

	public bool OpenRemoteBackpackFromUi(ulong targetSteamId, string displayName)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		return _remoteInventory?.OpenRemoteBackpack(targetSteamId, displayName) == true;
	}

	public bool OpenRemoteMedicalFromUi(ulong targetSteamId, string displayName)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		return _remoteMedical?.OpenRemoteMedical(targetSteamId, displayName) == true;
	}

	public bool CarryRemoteFromUi(ulong targetSteamId)
	{
		if (!_session.SessionActive || _playerInteraction.CarryBlockedByBuilding(targetSteamId))
		{
			return false;
		}

		_playerInteraction.SendCarryStartRequest(targetSteamId);
		return true;
	}

	public bool PiggybackRemoteFromUi(ulong targetSteamId)
	{
		if (!_session.SessionActive || _playerInteraction.CarryBlockedByBuilding(targetSteamId))
		{
			return false;
		}

		_playerInteraction.SendPiggybackRequest(targetSteamId);
		return true;
	}

	public bool CarryOnBackRemoteFromUi(ulong targetSteamId)
	{
		if (!_session.SessionActive || _playerInteraction.CarryBlockedByBuilding(targetSteamId))
		{
			return false;
		}

		_playerInteraction.SendCarryOnBackRequest(targetSteamId);
		return true;
	}

	public bool DropCarryFromUi(ulong carriedSteamId)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		_playerInteraction.SendCarryStopRequest(carriedSteamId);
		return true;
	}

	public bool PushRemoteFromUi(ulong targetSteamId)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		_playerInteraction.SendPushRequest(targetSteamId);
		return true;
	}

	public bool RecruitPlayerFromUi(ulong targetSteamId)
	{
		if (!_session.SessionActive)
		{
			return false;
		}

		return _traderRecruit?.TryRequestTraderRecruit(targetSteamId) == true;
	}

	public bool KickMemberFromUi(ulong targetSteamId) => _session.KickMember(targetSteamId, "kicked by host");

	public bool BanMemberFromUi(ulong targetSteamId) => _hostBan.Ban(targetSteamId, "banned by host");

	public bool UnbanMemberFromUi(ulong targetSteamId) => _hostBan.Unban(targetSteamId);

	public bool GrantCheatFromUi(ulong targetSteamId)
	{
		var changed = _hostCheat.Grant(targetSteamId, out _);
		if (!changed && !_hostCheat.IsGranted(targetSteamId))
		{
			return false;
		}

		// Match /op: a stale control frame that already reached the granted state
		// still repairs a member that missed the earlier absolute announcement.
		_cheatAnnouncement.AnnounceAll();
		return true;
	}

	public bool AddCheatWhitelistFromUi(ulong targetSteamId) => _hostCheat.AddToWhitelist(targetSteamId, out _);

	public bool RevokeCheatFromUi(ulong targetSteamId)
	{
		if (!_hostCheat.Revoke(targetSteamId, out _))
		{
			return false;
		}

		_cheatAnnouncement.AnnounceAll();
		return true;
	}

	public bool RemoveCheatWhitelistFromUi(ulong targetSteamId) => _hostCheat.RemoveFromWhitelist(targetSteamId, out _);
}
