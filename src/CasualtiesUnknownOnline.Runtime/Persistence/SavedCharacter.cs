using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// One <c>characters/&lt;playerKey&gt;.json</c> of a snapshot: the character
/// snapshot the game's own restore path consumes, bound to the transport-scoped
/// key it was written under (§3.4, decision 162).
/// </summary>
public sealed record SavedCharacter(string PlayerKey, CharacterDataMsg Character, string? DisplayName = null)
{
	internal string? ClientIdentityDigest { get; init; }
	// Links an already resolved claim to the same cut's terminal facts. Never used as a credential.
	internal ulong OwnerPeerId { get; init; }
	internal PlayerState? PendingPlayer { get; init; }
	internal IReadOnlyList<ItemState> PendingApplied { get; init; } = [];
}
