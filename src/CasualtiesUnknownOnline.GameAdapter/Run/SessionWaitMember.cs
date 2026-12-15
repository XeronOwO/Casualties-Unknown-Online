namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// Only the host knows the gate's waiting set. Other viewers have the peer's reported scene.
/// </summary>
internal sealed record SessionWaitMember(ulong SteamId, bool Handshaken, bool InWorld, string DisplayName, bool WaitingAtGate = false);
