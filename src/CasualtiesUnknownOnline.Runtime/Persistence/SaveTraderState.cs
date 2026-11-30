using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>One generated trader's state at a mid-run cut, keyed by its spawn position.</summary>
public sealed class SaveTraderState
{
	public NetVector2Msg Position { get; init; } = new();
	public NetVector2Msg MoveTarget { get; init; } = new();

	[JsonRequired]
	public int Character { get; init; }

	public float Reputation { get; init; }
	public float Hostility { get; init; }

	[JsonRequired]
	public int ValueGiven { get; init; }

	[JsonRequired]
	public int TotalValueGiven { get; init; }

	[JsonRequired]
	public int FreeAmount { get; init; }

	[JsonRequired]
	public bool FreeDressing { get; init; }

	[JsonRequired]
	public bool DidHug { get; init; }

	[JsonRequired]
	public bool DidMove { get; init; }

	[JsonRequired]
	public bool StartedConvo { get; init; }

	public float HaggleAmount { get; init; }
	public TraderItemMsg[] Items { get; init; } = [];

	internal static bool HasPayload(JsonElement entry) =>
		entry.TryGetProperty("trader", out var trader) && trader.ValueKind == JsonValueKind.Object
		&& HasFinitePosition(trader, "position") && HasFinitePosition(trader, "moveTarget")
		&& HasFiniteSingle(trader, "reputation") && HasFiniteSingle(trader, "hostility")
		&& HasFiniteSingle(trader, "haggleAmount")
		&& trader.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
		&& items.EnumerateArray().All(offer => offer.ValueKind == JsonValueKind.Object
			&& offer.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
			&& !string.IsNullOrWhiteSpace(id.GetString())
			&& offer.TryGetProperty("value", out _)
			&& offer.TryGetProperty("preference", out var preference) && preference.ValueKind == JsonValueKind.Number
			&& preference.TryGetByte(out var category) && category <= 2
			&& offer.TryGetProperty("bought", out _));

	private static bool HasFinitePosition(JsonElement entry, string property) =>
		entry.TryGetProperty(property, out var position) && position.ValueKind == JsonValueKind.Object
		&& HasFiniteSingle(position, "x") && HasFiniteSingle(position, "y");

	private static bool HasFiniteSingle(JsonElement entry, string property) =>
		entry.TryGetProperty(property, out var number) && number.ValueKind == JsonValueKind.Number
		&& number.TryGetSingle(out var value) && !float.IsInfinity(value);
}
