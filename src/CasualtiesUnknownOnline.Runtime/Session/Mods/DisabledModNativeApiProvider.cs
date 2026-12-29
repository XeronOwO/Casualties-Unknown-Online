using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>
/// The default <see cref="IModNativeApiProvider"/> in the Runtime-only
/// composition: tests and non-game hosts do not have a Game Adapter seam wired,
/// so every native operation is refused instead of touching a missing adapter
/// implementation. The production plugin replaces this registration with the
/// Game Adapter's real provider through <c>extraRegistrations</c>.
/// </summary>
internal sealed class DisabledModNativeApiProvider : IModNativeApiProvider
{
	public bool TryDetonate(ModExplosion blast) => false;
	public bool TryReplay(ModExplosion blast) => false;
	public bool TryReduceBleeding(int limbInstanceId, float fraction) => false;

	public bool IsRegistered(string operation) => false;

	public bool TryGetPlayerBodyOwner(int bodyInstanceId, out ulong playerId)
	{
		playerId = 0;
		return false;
	}

	public bool TryGetLocalPlayerState(out IModNativeLocalPlayerState state)
	{
		state = null!;
		return false;
	}
}
