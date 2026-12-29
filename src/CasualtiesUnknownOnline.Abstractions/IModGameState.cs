namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// The read-only game-state projection available to a synchronized/authoritative
/// mod (Phase 4 Mod API). This surface exposes framework-held state that is
/// already arriving over the sync streams—never Unity objects, never live
/// game-assembly types—so a mod can build presentation/coordination logic
/// without touching the Game Adapter.
///
/// Reading requires <see cref="ModPermission.ReadGameState"/>: nothing is
/// implicit. The view is a point-in-time snapshot at the moment of the call;
/// a mod that needs continuous updates re-reads on its own cadence (for example
/// in <see cref="ICuoService.Update"/>).
/// </summary>
public interface IModGameState
{
	/// <summary>
	/// True when this mod copy declares <see cref="ModPermission.ReadGameState"/>.
	/// Every read method also checks and logs this before acting.
	/// </summary>
	bool CanRead { get; }

	/// <summary>
	/// Opaque identifier for the current period of player combat. Zero when
	/// disabled, outside the world, before host approval or without ReadGameState.
	/// Capture at release and require the same nonzero value at impact.
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	ulong PvpActivationId { get; }

	/// <summary>
	/// Try to read the latest known player-state projection for one SteamId.
	/// Returns false when the mod lacks <see cref="ModPermission.ReadGameState"/>
	/// or when no character-data snapshot has arrived for that player yet.
	/// </summary>
	bool TryGetPlayer(ulong steamId, out IModPlayerState player);

	/// <summary>
	/// Read the last replicated position of a local or remote player in the world.
	/// Returns false without ReadGameState, presence or a player entity.
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool TryGetPlayerPosition(ulong steamId, out float x, out float y);

	/// <summary>Read the committed run baseline. Returns false before a baseline is available or without ReadGameState.</summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool TryGetRun(out IModRunState run);

	/// <summary>
	/// Try to read the framework's own fact for one item instance id: what the
	/// item is and where it is now, wherever it has moved since it was created.
	/// This is the read a mod that recorded an id follows that item with, and it
	/// is the only read that reaches an item applied to a limb — such an item is
	/// NOT an inventory entry, because the player does not carry it.
	///
	/// <para>
	/// Returns false when the mod lacks <see cref="ModPermission.ReadGameState"/>
	/// or when this client's kernel holds no fact for that id — which includes id 0
	/// ("not yet allocated"), and, on a client that has not yet received the join
	/// checkpoint, every id. An item whose life ENDED is not a false: its row stays
	/// readable at <see cref="ModItemLocation.Terminal"/>, so "this id ended"
	/// stays distinguishable from "this id never existed". An id names one item
	/// for its whole life and is never issued again.
	/// </para>
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	bool TryGetItem(ulong instanceId, out IModItemState item);
}
