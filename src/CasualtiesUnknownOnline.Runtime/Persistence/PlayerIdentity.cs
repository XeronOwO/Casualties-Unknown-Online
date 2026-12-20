namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>The first verified key owns new snapshots. Others can reclaim the same player's earlier snapshots.</summary>
internal sealed record PlayerIdentity(ulong PeerId, string DisplayName, string[] OwnerKeys);
