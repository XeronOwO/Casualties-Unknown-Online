using System;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Steam;

namespace CasualtiesUnknownOnline.ModTool;

internal sealed class LocalLobby : ISteamService, INetworkTransport, ITransportIdentity
{
	public bool IsInitialized => true;
	public bool IsActive => true;
	public bool EndsWithTheSession => false;
	public ulong LocalSteamId => 1001;
	public ulong GetLobbyOwner() => LocalSteamId;
	public ulong[] GetLobbyMembers() => [LocalSteamId];
	public string GetPersonaName(ulong steamId) => LocalDisplayName;
	public PlayerColorValue? LocalPlayerColor { get; private set; }
	public void SetLocalPlayerColor(PlayerColorValue? color) => LocalPlayerColor = color;
	public void LeaveLobby() => LobbyLeft?.Invoke(1);
	public event Action<ulong>? LobbyCreated;
	public event Action<ulong>? LobbyEntered { add { } remove { } }
	public event Action<ulong>? LobbyLeft;
	internal void Open() => LobbyCreated?.Invoke(1);
	public event Action<ulong, byte[]>? MessageReceived { add { } remove { } }
	public bool SendTo(ulong steamId, byte[] data, bool reliable) => false;
	public void Poll() { }
	public bool IsIpDirect => true;
	public ulong LocalPeerId => LocalSteamId;
	public string LocalDisplayName => "Offline";
	public string? VerifiedDirectFingerprint(ulong peerId) => null;
	public string[] CharacterOwners(ulong peerId) => [];
}
