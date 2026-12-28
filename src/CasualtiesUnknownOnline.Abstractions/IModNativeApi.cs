namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Read-only native operations registered by the Game Adapter. Each method
/// checks <see cref="ModPermission.AccessNativeApi"/> and registration before
/// reading a value. Results are typed snapshots or scalar values. Unity and
/// game objects stay in the adapter. Permission denials are logged.
/// </summary>
[ApiStability(ApiStabilityLevel.Advanced)]
public interface IModNativeApi
{
	/// <summary>
	/// True when this mod copy declares <see cref="ModPermission.AccessNativeApi"/>.
	/// Each read independently enforces this permission.
	/// </summary>
	bool CanAccess { get; }

	/// <summary>
	/// True when the named operation is registered by the Game Adapter and this
	/// mod copy has <see cref="ModPermission.AccessNativeApi"/>. The availability
	/// probe of a game-build-sensitive surface: an adapter built for a different
	/// game build may register a different operation set.
	/// </summary>
	bool CanInvoke(string operation);

	/// <summary>
	/// The registered <see cref="ModNativeApiOperations.LocalPlayerState"/>
	/// operation — the typed way in. Returns false (with a framework log) when
	/// the mod lacks <see cref="ModPermission.AccessNativeApi"/> or the local
	/// body is not available in the world.
	/// </summary>
	bool TryGetLocalPlayerState(out IModNativeLocalPlayerState state);

	/// <summary>
	/// Resolve an active player's Body component on the game thread, including
	/// the display copy of the currently focused patient. Other inactive bodies,
	/// missing bodies and nonplayers return false and zero. The instance ID is
	/// local to this scene. Never serialize it or use it as proof of authority.
	/// </summary>
	bool TryGetPlayerBodyOwner(int bodyInstanceId, out ulong playerId);
}
