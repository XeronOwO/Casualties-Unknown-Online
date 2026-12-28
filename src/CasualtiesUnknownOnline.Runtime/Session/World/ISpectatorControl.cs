namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>The observer controls only their own view. Ordinary watching follows the host's
/// rules and the observer's condition. An explicit game mode lasts until the player leaves it.</summary>
public interface ISpectatorControl
{
	bool IsWatching { get; }

	bool IsSpectator { get; }

	bool IsCommandSpectator { get; }

	bool CanWatch { get; }

	/// <summary>A second living subject can be followed from here.</summary>
	bool CanCycleWatch { get; }

	/// <summary>The native end screen already offers the way into observation.</summary>
	bool OffersWatchFromReceipt { get; }

	bool CanFreeFly { get; }

	/// <summary>Apply the explicit override after the command has checked cheat permissions.</summary>
	bool EnterSpectatorMode();

	void ExitSpectatorMode();

	bool IsFreeFly { get; }

	ulong WatchingSteamId { get; }

	bool TryWatch(ulong steamId);

	void StopWatching();

	bool TrySetFreeFly(bool wanted);

	/// <summary>The original independent camera, after an explicit cheat permission check.</summary>
	bool TryToggleIndependentCamera(out bool enabled);
}
