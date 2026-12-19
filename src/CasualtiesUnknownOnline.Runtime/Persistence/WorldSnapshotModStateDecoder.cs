using System;
using System.Collections.Generic;
using System.Text.Json;
using CasualtiesUnknownOnline.Runtime.Session.Mods;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Validates and salvages Mod-state rows independently from the kernel domains.</summary>
internal sealed class WorldSnapshotModStateDecoder
{
	private readonly List<SaveModWorldStateRow> _rows = [];
	private readonly HashSet<(string ModId, string Scope, ulong ItemId, string Key)> _keys = [];

	internal IReadOnlyList<SaveModWorldStateRow> Rows => _rows;

	internal void DecodeEntry(JsonElement entry, SalvageSession session, string id, string path)
	{
		var row = Decode(entry, session, id, path);
		if (row is null)
		{
			return;
		}

		if (row.SchemaVersion != 1 || string.IsNullOrWhiteSpace(row.ModId) || row.ModSchemaVersion < 1)
		{
			session.Skip(id, "the Mod-state row has invalid identity or schema metadata", path);
			return;
		}

		var isMetadata = string.Equals(row.Scope, "metadata", StringComparison.Ordinal);
		var isWorldValue = string.Equals(row.Scope, "world", StringComparison.Ordinal);
		var isItemValue = string.Equals(row.Scope, "item", StringComparison.Ordinal);
		if (isMetadata)
		{
			if (row.ItemInstanceId != 0 || row.Key is not "" || row.Value is not { Length: 0 })
			{
				session.Skip(id, "a Mod-state metadata row carries value fields", path);
				return;
			}
		}
		else if ((!isWorldValue && !isItemValue)
			|| (isWorldValue && row.ItemInstanceId != 0)
			|| (isItemValue && row.ItemInstanceId == 0)
			|| !ModStatePolicy.IsValidKey(row.Key))
		{
			session.Skip(id, "the Mod-state row has an invalid scope, item id or key", path);
			return;
		}

		if (!isMetadata)
		{
			if (row.Value is null)
			{
				session.Skip(id, "the Mod-state value cannot be decoded", "the value is null");
				return;
			}

			if (!ModValueCodec.TryDecode(row.Value, ModStatePolicy.MaxValueBytes, out _, out var refusal))
			{
				session.Skip(id, "the Mod-state value cannot be decoded", refusal ?? path);
				return;
			}
		}

		if (!_keys.Add((row.ModId, row.Scope, row.ItemInstanceId, row.Key)))
		{
			session.Skip(id, "the snapshot carries a duplicate Mod-state row", path);
			return;
		}

		_rows.Add(row);
	}

	private static SaveModWorldStateRow? Decode(JsonElement entry, SalvageSession session, string id, string path)
	{
		if (entry.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
		{
			session.Skip(id, "the entry is JSON null, not a row of this domain", path);
			return null;
		}

		try
		{
			return JsonSerializer.Deserialize<SaveModWorldStateRow>(entry.GetRawText(), SaveArchiveJson.Options);
		}
		catch (JsonException ex)
		{
			session.Skip(id, "the entry is not a readable SaveModWorldStateRow", ex.Message);
			return null;
		}
	}
}
