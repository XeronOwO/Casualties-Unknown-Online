using System.Linq;
using System.Text.Json;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Checks required fields before a snapshot can apply deserialized defaults to the world.</summary>
internal static class WorldSnapshotRowValidator
{
	/// <summary>
	/// True = the row carries a COMPLETE payload for the kind it declares. A kind
	/// this build does not know is NOT an error (a newer writer's row, §6.1), so it
	/// answers false and is skipped. A known kind whose payload is missing, is not
	/// an object, or omits a field is malformed: its fields would deserialize to
	/// type defaults (block 0 at (0,0), a radiation line at 0/0) and those defaults
	/// would be written onto the world as if they had been recorded — the field
	/// NAMES are therefore read off the raw JSON, where absent and zero are
	/// distinguishable.
	/// </summary>
	internal static bool HasPayload(JsonElement entry, SaveWorldBlockRow row) => row.Kind switch
	{
		SaveWorldBlockRow.BlockStateKind => HasAllProperties(entry, "blockState", "x", "y", "block"),
		SaveWorldBlockRow.NativeBlockDamageKind => row.NativeBlockDamage is { Block: > 0, Damage: >= 0f }
			&& HasAllProperties(entry, "nativeBlockDamage", "x", "y", "damage", "block"),
		_ => false,
	};

	internal static bool HasPayload(JsonElement entry, SaveWorldTransientRow row) => row.Kind switch
	{
		SaveWorldTransientRow.KeypadKind => HasPosition(entry, "keypad") && HasAllProperties(entry, "keypad", "code"),
		SaveWorldTransientRow.GeyserKind => HasPosition(entry, "geyser") && HasAllProperties(entry, "geyser", "liquidType"),
		SaveWorldTransientRow.GeneratedGeysersKind => IsGeneratedLayout(entry, "generatedGeysers", hasSpikeState: false),
		SaveWorldTransientRow.GeneratedSpikesKind => IsGeneratedLayout(entry, "generatedSpikes", hasSpikeState: true),
		SaveWorldTransientRow.TraderKind => SaveTraderState.HasPayload(entry),
		SaveWorldTransientRow.RadiationLineKind => HasAllProperties(entry, "radiationLine", "active", "timeGone"),
		_ => false,
	};

	internal static bool HasPayload(JsonElement entry, SaveWorldEntityRow row) => row.Kind switch
	{
		SaveWorldEntityRow.PlacedNativeStructureKind => entry.TryGetProperty("placedNativeStructure", out var structure)
			&& structure.ValueKind == JsonValueKind.Object
			&& structure.TryGetProperty("structureId", out var id) && id.ValueKind == JsonValueKind.String
			&& structure.TryGetProperty("originX", out var x) && x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)
			&& structure.TryGetProperty("originY", out var y) && y.ValueKind == JsonValueKind.Number && y.TryGetInt32(out _)
			&& structure.TryGetProperty("creatorSteamId", out var creator) && creator.ValueKind == JsonValueKind.Number
			&& creator.TryGetUInt64(out var creatorSteamId) && creatorSteamId != 0,
		_ => true,
	};

	private static bool IsGeneratedLayout(JsonElement entry, string property, bool hasSpikeState) =>
		entry.TryGetProperty(property, out var layout) && layout.ValueKind == JsonValueKind.Array
		&& layout.EnumerateArray().All(position => position.ValueKind == JsonValueKind.Object
			&& HasFiniteSingle(position, "x") && HasFiniteSingle(position, "y")
			&& (!hasSpikeState || (HasFiniteSingle(position, "rotation")
				&& position.TryGetProperty("spent", out var spent) && spent.ValueKind is JsonValueKind.True or JsonValueKind.False))
			&& position.TryGetProperty("supportX", out var sx) && sx.ValueKind == JsonValueKind.Number && sx.TryGetInt32(out _)
			&& position.TryGetProperty("supportY", out var sy) && sy.ValueKind == JsonValueKind.Number && sy.TryGetInt32(out _));

	private static bool HasFiniteSingle(JsonElement entry, string property) =>
		entry.TryGetProperty(property, out var number) && number.ValueKind == JsonValueKind.Number
		&& number.TryGetSingle(out var value) && !float.IsInfinity(value);

	/// <summary>
	/// A missing clock or recipe list would deserialize to a valid-looking zero
	/// or empty list. Check the required fields on the JSON itself.
	/// The optional layer timer is nullable and keeps its absence at a layer boundary.
	/// </summary>
	internal static bool HasPayload(JsonElement entry, SaveRunRow row) => row.Kind switch
	{
		SaveRunRow.RunKind => HasAllProperties(entry, "run", "randomState"),
		SaveRunRow.NativeRunFieldsKind => HasAllProperties(entry, "nativeRunFields", "savedRunTime", "recipes"),
		_ => false,
	};

	/// <summary>
	/// A transient fact is keyed by its entity's WORLD POSITION, so the position must
	/// carry both coordinates: `"position": {}` or a half-written `{"y":9}` would
	/// deserialize to a real-looking `(0,0)` / `(0,9)` and be handed to the applier
	/// as if the fact belonged to that cell.
	/// </summary>
	private static bool HasPosition(JsonElement entry, string payloadName) =>
		entry.TryGetProperty(payloadName, out var payload)
		&& payload.ValueKind == JsonValueKind.Object
		&& payload.TryGetProperty("position", out var position)
		&& position.ValueKind == JsonValueKind.Object
		&& position.TryGetProperty("x", out var x)
		&& position.TryGetProperty("y", out var y)
		&& x.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
		&& y.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);

	private static bool HasAllProperties(JsonElement entry, string payloadName, params string[] propertyNames)
	{
		if (!entry.TryGetProperty(payloadName, out var payload) || payload.ValueKind != JsonValueKind.Object)
		{
			return false;
		}

		foreach (var name in propertyNames)
		{
			// Only the NAMES are checked, and a nested group counts as one property
			// (`keypad.position` is present or the row is malformed). That is enough
			// to reject the dangerous row — a payload missing its cell or its
			// position would otherwise deserialize to a real-looking (0,0) — without
			// inventing a field-by-field schema the format doc does not define.
			if (!payload.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
			{
				return false;
			}
		}

		return true;
	}
}
