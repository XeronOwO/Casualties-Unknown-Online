using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// One row of <c>world-transients.json</c> (§3.4): the world facts that are
/// neither a block nor a kernel-domain entity and that no regeneration would
/// reproduce. Keypad codes and geyser liquid types are <b>decided</b> values —
/// they must be carried, never re-rolled (S3's approved decisions) — and the
/// radiation line's active flag and descent are host world state a late joiner
/// is already aligned to over the wire. Trader rows carry the stock and trade
/// state that changes during play. The generated position identifies each
/// native object across restores, including traders that have moved.
/// </summary>
public sealed class SaveWorldTransientRow
{
	/// <summary>Identifies the native table carried by this row.</summary>
	public string Kind { get; init; } = string.Empty;

	public KeypadEntryMsg? Keypad { get; init; }

	public GeyserStateEntryMsg? Geyser { get; init; }
	public IReadOnlyList<SaveGeneratedGeyserPlacement>? GeneratedGeysers { get; init; }
	public IReadOnlyList<SaveGeneratedSpikePlacement>? GeneratedSpikes { get; init; }
	public SaveTraderState? Trader { get; init; }

	public RadiationLineStateMsg? RadiationLine { get; init; }

	public static SaveWorldTransientRow OfKeypad(KeypadEntryMsg code) =>
		new() { Kind = KeypadKind, Keypad = code };

	public static SaveWorldTransientRow OfGeyser(GeyserStateEntryMsg geyser) =>
		new() { Kind = GeyserKind, Geyser = geyser };

	public static SaveWorldTransientRow OfGeneratedGeysers(IReadOnlyList<SaveGeneratedGeyserPlacement> placements) =>
		new() { Kind = GeneratedGeysersKind, GeneratedGeysers = placements };

	public static SaveWorldTransientRow OfGeneratedSpikes(IReadOnlyList<SaveGeneratedSpikePlacement> placements) =>
		new() { Kind = GeneratedSpikesKind, GeneratedSpikes = placements };

	public static SaveWorldTransientRow OfTrader(SaveTraderState trader) =>
		new() { Kind = TraderKind, Trader = trader };

	public static SaveWorldTransientRow OfRadiationLine(RadiationLineStateMsg state) =>
		new() { Kind = RadiationLineKind, RadiationLine = state };

	/// <summary>The row's identity for the damage report: the entity's world position, or its kind when it has none.</summary>
	public string Describe() => Kind switch
	{
		KeypadKind => $"keypad at {Position(Keypad?.Position)}",
		GeyserKind => $"geyser at {Position(Geyser?.Position)}",
		GeneratedGeysersKind => "generated geyser layout",
		GeneratedSpikesKind => "generated spike layout",
		TraderKind => $"trader at {Position(Trader?.Position)}",
		RadiationLineKind => $"radiation-line active={RadiationLine?.Active.ToString() ?? "?"}",
		_ => $"<{Kind}>",
	};

	private static string Position(NetVector2Msg? position) =>
		position is null ? "<no position>" : $"({position.X},{position.Y})";

	public const string KeypadKind = "keypad";
	public const string GeyserKind = "geyser";
	public const string GeneratedGeysersKind = "generated-geysers";
	public const string GeneratedSpikesKind = "generated-spikes";
	public const string TraderKind = "trader";
	public const string RadiationLineKind = "radiation-line";
}
