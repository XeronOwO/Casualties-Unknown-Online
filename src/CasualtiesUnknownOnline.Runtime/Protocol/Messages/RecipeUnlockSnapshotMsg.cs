using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// The recipe state snapshot of the SENDER — every index whose recipe currently
/// draws no INT requirement (<c>Recipe.INT == 0</c>, the state the game's own
/// blueprint use writes at <c>Item.cs:4284</c>). It is the absolute form of
/// <see cref="RecipeUnlockMsg"/> and exists because that message is one-shot:
/// the recipe table is a per-process static, so a swallowed report/relay or a
/// member that joined after the unlock had nothing to heal it.
///
/// Direction: guest → host report of the guest's set (the swallowed-report
/// fallback, re-sent on the shared cadence until the host's set carries it);
/// host → guest the host's authoritative set (world entry / 60 s repair).
/// The host merges a guest's set — an unlock is monotonic and irreversible on
/// the side that spent the blueprint, so a union is the only merge that can lose
/// nothing — and relays the indices it did not hold through the ordinary
/// unlock path, which is what keeps the host the authority over the set.
///
/// <see cref="SharedRecipeIndexes"/> carries visibility discovered from a
/// member's own Intelligence threshold separately from blueprint unlocks. Those
/// entries set <c>Recipe.specialKnown</c> and leave <c>Recipe.INT</c> unchanged.
/// <see cref="RunEpoch"/> prevents a delayed snapshot from a previous run from
/// being applied to a new one. Index 0 is valid (blueprints roll
/// <c>RecipeRange(0, Count)</c>).
/// </summary>
[ProtoContract]
public sealed class RecipeUnlockSnapshotMsg
{
	[ProtoMember(1)]
	public List<int> RecipeIndexes { get; set; } = [];

	[ProtoMember(2)]
	public ulong RunEpoch { get; set; }

	[ProtoMember(3)]
	public List<int> SharedRecipeIndexes { get; set; } = [];
}
