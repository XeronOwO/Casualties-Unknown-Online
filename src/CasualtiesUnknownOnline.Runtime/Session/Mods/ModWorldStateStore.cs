using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>One host's in-memory Mod data for the currently selected CUO world.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ModWorldStateStore
{
	internal ModWorldStateStore(ILogger<ModWorldStateStore> log)
	{
		_log = log;
	}

	private readonly ILogger<ModWorldStateStore> _log;
	private readonly Dictionary<string, ModWorldEntry> _mods = [];
	private string _worldId = string.Empty;

	internal bool HasWorld => _worldId.Length > 0;

	internal void SelectEmptyWorld(string worldId)
	{
		_worldId = worldId;
		_mods.Clear();
	}

	internal void Clear()
	{
		_worldId = string.Empty;
		_mods.Clear();
	}

	internal void ReplaceWorld(string worldId, IReadOnlyList<SaveModWorldStateRow> rows)
	{
		_worldId = worldId;
		_mods.Clear();
		foreach (var row in rows)
		{
			RestoreRow(row);
		}
	}

	internal IReadOnlyList<SaveModWorldStateRow> Capture(string worldId, HashSet<ulong>? retainedItemIds = null)
	{
		if (!string.Equals(_worldId, worldId, StringComparison.Ordinal))
		{
			return [];
		}

		var rows = new List<SaveModWorldStateRow>();
		foreach (var mod in _mods.Values.OrderBy(entry => entry.ModId, StringComparer.Ordinal))
		{
			rows.Add(new SaveModWorldStateRow
			{
				ModId = mod.ModId,
				ModVersion = mod.ModVersion,
				ModSchemaVersion = mod.SchemaVersion,
				Scope = "metadata",
			});

			foreach (var pair in mod.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				AddValueRow(rows, mod, "world", 0, pair.Key, pair.Value);
			}

			foreach (var item in mod.Items.OrderBy(pair => pair.Key))
			{
				if (retainedItemIds is not null && !retainedItemIds.Contains(item.Key))
				{
					continue;
				}

				foreach (var pair in item.Value.OrderBy(pair => pair.Key, StringComparer.Ordinal))
				{
					AddValueRow(rows, mod, "item", item.Key, pair.Key, pair.Value);
				}
			}
		}

		return rows;
	}

	internal void PruneItems(string worldId, HashSet<ulong> retainedItemIds)
	{
		if (!string.Equals(_worldId, worldId, StringComparison.Ordinal))
		{
			return;
		}

		foreach (var mod in _mods.Values)
		{
			foreach (var itemId in mod.Items.Keys.Where(itemId => !retainedItemIds.Contains(itemId)).ToArray())
			{
				mod.Items.Remove(itemId);
			}
		}
	}

	internal IModWorldState CreateAdapter(ModManifest manifest, SessionService session, IKernelItemFacts itemFacts) =>
		new ModWorldStateAdapter(this, manifest, session, itemFacts, _log);

	internal bool TryGetValue(string modId, string key, out ModValue? value)
	{
		value = null;
		if (!_mods.TryGetValue(modId, out var entry) || !entry.Values.TryGetValue(key, out var found))
		{
			return false;
		}

		value = found;
		return true;
	}

	internal IReadOnlyCollection<string> GetKeys(string modId) =>
		_mods.TryGetValue(modId, out var entry) ? entry.Values.Keys.ToArray() : [];

	internal int GetCount(string modId) => _mods.TryGetValue(modId, out var entry) ? entry.Values.Count : 0;

	internal int GetSchemaVersion(string modId) => _mods.TryGetValue(modId, out var entry) ? entry.SchemaVersion : 1;

	internal bool TrySetSchemaVersion(ModManifest manifest, int schemaVersion)
	{
		if (schemaVersion < 1)
		{
			_log.LogWarning("[Mods] {ModId} tried to set a non-positive world-state schema version {Version} — refused.", manifest.Id, schemaVersion);
			return false;
		}

		var entry = GetOrCreate(manifest);
		entry.SchemaVersion = schemaVersion;
		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TrySet(ModManifest manifest, string key, ModValue value)
	{
		if (!CanWriteValue(manifest, key, value))
		{
			return false;
		}

		var entry = GetOrCreate(manifest);
		if (!entry.Values.ContainsKey(key) && !CanAddValue(entry))
		{
			LogValueCap(manifest, key);
			return false;
		}

		entry.Values[key] = value;
		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TryRemove(ModManifest manifest, string key)
	{
		if (!_mods.TryGetValue(manifest.Id, out var entry) || !entry.Values.Remove(key))
		{
			return false;
		}

		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TryClear(ModManifest manifest)
	{
		var entry = GetOrCreate(manifest);
		entry.Values.Clear();
		entry.Items.Clear();
		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TryGetItemValue(string modId, ulong itemId, string key, out ModValue? value)
	{
		value = null;
		if (!_mods.TryGetValue(modId, out var entry)
			|| !entry.Items.TryGetValue(itemId, out var item)
			|| !item.TryGetValue(key, out var found))
		{
			return false;
		}

		value = found;
		return true;
	}

	internal bool TrySetItemValue(ModManifest manifest, ulong itemId, string key, ModValue value)
	{
		if (itemId == 0 || !CanWriteValue(manifest, key, value))
		{
			if (itemId == 0)
			{
				_log.LogWarning("[Mods] {ModId} tried to write item data with item id 0 — refused.", manifest.Id);
			}
			return false;
		}

		var entry = GetOrCreate(manifest);
		var hasItem = entry.Items.TryGetValue(itemId, out var item);
		if ((!hasItem || !item!.ContainsKey(key)) && !CanAddValue(entry))
		{
			LogValueCap(manifest, key);
			return false;
		}

		item ??= entry.Items[itemId] = [];
		item[key] = value;
		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TryRemoveItemValue(ModManifest manifest, ulong itemId, string key)
	{
		if (!_mods.TryGetValue(manifest.Id, out var entry)
			|| !entry.Items.TryGetValue(itemId, out var item)
			|| !item.Remove(key))
		{
			return false;
		}

		if (item.Count == 0)
		{
			entry.Items.Remove(itemId);
		}

		entry.ModVersion = manifest.Version;
		return true;
	}

	internal bool TryClearItemValues(ModManifest manifest, ulong itemId)
	{
		if (!_mods.TryGetValue(manifest.Id, out var entry) || !entry.Items.Remove(itemId))
		{
			return false;
		}

		entry.ModVersion = manifest.Version;
		return true;
	}

	private void RestoreRow(SaveModWorldStateRow row)
	{
		if (row.SchemaVersion != 1 || string.IsNullOrWhiteSpace(row.ModId) || row.ModSchemaVersion < 1)
		{
			_log.LogWarning("[Mods] Invalid world-state archive row was skipped.");
			return;
		}

		var entry = GetOrCreate(row.ModId, row.ModVersion, row.ModSchemaVersion);
		if (entry.SchemaVersion != row.ModSchemaVersion)
		{
			_log.LogWarning("[Mods] {ModId} world-state archive rows disagree on schema version — row skipped.", row.ModId);
			return;
		}

		if (row.Scope == "metadata")
		{
			return;
		}

		if (!ModStatePolicy.IsValidKey(row.Key)
			|| (row.Scope == "world" && row.ItemInstanceId != 0)
			|| (row.Scope == "item" && row.ItemInstanceId == 0)
			|| (row.Scope != "world" && row.Scope != "item"))
		{
			_log.LogWarning("[Mods] {ModId}/{Key} has invalid world-state row metadata — row skipped.", row.ModId, row.Key);
			return;
		}

		if (!ModValueCodec.TryDecode(row.Value, ModStatePolicy.MaxValueBytes, out var value, out var refusal))
		{
			_log.LogWarning("[Mods] {ModId}/{Key} carries a stored world-state value the framework cannot read — row skipped ({Reason}).",
				row.ModId, row.Key, refusal);
			return;
		}

		if (entry.ValueCount >= ModStatePolicy.MaxKeysPerMod)
		{
			_log.LogWarning("[Mods] {ModId} exceeded the {Cap}-value world-state cap while restoring — row skipped.", row.ModId, ModStatePolicy.MaxKeysPerMod);
			return;
		}

		if (row.Scope == "world")
		{
			if (!entry.Values.TryAdd(row.Key, value!))
			{
				_log.LogWarning("[Mods] {ModId}/{Key} has a duplicate world-state key — row skipped.", row.ModId, row.Key);
			}
			return;
		}

		if (!entry.Items.TryGetValue(row.ItemInstanceId, out var item))
		{
			item = entry.Items[row.ItemInstanceId] = [];
		}

		if (!item.TryAdd(row.Key, value!))
		{
			if (item.Count == 0)
			{
				entry.Items.Remove(row.ItemInstanceId);
			}
			_log.LogWarning("[Mods] {ModId}/{ItemId}/{Key} has a duplicate item-state key — row skipped.", row.ModId, row.ItemInstanceId, row.Key);
		}
	}

	private ModWorldEntry GetOrCreate(ModManifest manifest) => GetOrCreate(manifest.Id, manifest.Version, 1);

	private ModWorldEntry GetOrCreate(string modId, string modVersion, int schemaVersion)
	{
		if (!_mods.TryGetValue(modId, out var entry))
		{
			entry = new ModWorldEntry(modId, modVersion, schemaVersion);
			_mods[modId] = entry;
		}

		return entry;
	}

	private static bool CanAddValue(ModWorldEntry entry) => entry.ValueCount < ModStatePolicy.MaxKeysPerMod;

	private bool CanWriteValue(ModManifest manifest, string key, ModValue value)
	{
		if (!ModStatePolicy.IsValidKey(key))
		{
			_log.LogWarning("[Mods] {ModId} tried to write an invalid world-state key {Key} — refused.", manifest.Id, key);
			return false;
		}

		if (!ModStatePolicy.IsValidValue(value, out var refusal))
		{
			_log.LogWarning("[Mods] {ModId} tried to write world state {Key} with a value the framework cannot carry — {Reason}",
				manifest.Id, key, refusal);
			return false;
		}

		return true;
	}

	private void LogValueCap(ModManifest manifest, string key) =>
		_log.LogWarning("[Mods] {ModId} reached the {Cap}-value world-state cap — key {Key} refused.",
			manifest.Id, ModStatePolicy.MaxKeysPerMod, key);

	private void AddValueRow(List<SaveModWorldStateRow> rows, ModWorldEntry mod, string scope, ulong itemId, string key, ModValue value)
	{
		if (!ModValueCodec.TryEncode(value, ModStatePolicy.MaxValueBytes, out var encoded, out var refusal))
		{
			_log.LogError("[Mods] {ModId}/{Key} cannot be written to the world archive — value skipped ({Reason}).", mod.ModId, key, refusal);
			return;
		}

		rows.Add(new SaveModWorldStateRow
		{
			ModId = mod.ModId,
			ModVersion = mod.ModVersion,
			ModSchemaVersion = mod.SchemaVersion,
			Scope = scope,
			ItemInstanceId = itemId,
			Key = key,
			Value = encoded,
		});
	}

	private sealed class ModWorldEntry(string modId, string modVersion, int schemaVersion)
	{
		internal string ModId { get; } = modId;
		internal string ModVersion { get; set; } = modVersion;
		internal int SchemaVersion { get; set; } = schemaVersion;
		internal Dictionary<string, ModValue> Values { get; } = [];
		internal Dictionary<ulong, Dictionary<string, ModValue>> Items { get; } = [];
		internal int ValueCount => Values.Count + Items.Values.Sum(item => item.Count);
	}

	private sealed class ModWorldStateAdapter(
		ModWorldStateStore store,
		ModManifest manifest,
		SessionService session,
		IKernelItemFacts itemFacts,
		ILogger log) : IModWorldState
	{
		private readonly IModWorldItemData _items = new ModWorldItemDataAdapter(store, manifest, session, itemFacts, log);

		// A mod can check readiness during a scene change without attempting a write.
		// Actual reads and writes still report every denied operation through CanAccess.
		private bool HasActiveWorld => session.Role == SessionRole.Host && session.LocalInWorld && store.HasWorld;
		public bool CanWrite => HasActiveWorld && ModPermissionGate.HasPermission(manifest, ModPermission.WriteGameState);

		public int SchemaVersion => store.GetSchemaVersion(manifest.Id);

		public IReadOnlyCollection<string> Keys => store.GetKeys(manifest.Id);

		public int Count => store.GetCount(manifest.Id);

		public IModWorldItemData Items => _items;

		public bool TrySetSchemaVersion(int schemaVersion) => CanAccess("set its world-state schema version")
			&& store.TrySetSchemaVersion(manifest, schemaVersion);

		public bool TryGet(string key, out ModValue? value)
		{
			if (!CanAccessKey("read", key))
			{
				value = null;
				return false;
			}

			return store.TryGetValue(manifest.Id, key, out value);
		}

		public bool TrySet(string key, ModValue value) => CanAccessKey("write", key) && store.TrySet(manifest, key, value);

		public bool TryRemove(string key) => CanAccessKey("remove", key) && store.TryRemove(manifest, key);

		public bool TryClear() => CanAccess("clear") && store.TryClear(manifest);

		private bool CanAccessKey(string action, string key)
		{
			if (!CanAccess(action))
			{
				return false;
			}

			if (!ModStatePolicy.IsValidKey(key))
			{
				log.LogWarning("[Mods] {ModId} tried to {Action} world state with an invalid key {Key} — refused.", manifest.Id, action, key);
				return false;
			}

			return true;
		}

		private bool CanAccess(string action)
		{
			if (!HasActiveWorld)
			{
				log.LogWarning("[Mods] {ModId} cannot {Action} its world state: only a host with an active CUO world can access it.", manifest.Id, action);
				return false;
			}

			return ModPermissionGate.Try(log, manifest, ModPermission.WriteGameState);
		}
	}

	private sealed class ModWorldItemDataAdapter(
		ModWorldStateStore store,
		ModManifest manifest,
		SessionService session,
		IKernelItemFacts itemFacts,
		ILogger log) : IModWorldItemData
	{
		public bool TryGet(ulong itemInstanceId, string key, out ModValue? value)
		{
			if (!CanAccess("read", itemInstanceId, key))
			{
				value = null;
				return false;
			}

			var item = itemFacts.FindItem(itemInstanceId);
			if (item is null || item.Value.Location.Kind == ItemLocationKind.Terminal)
			{
				store.TryClearItemValues(manifest, itemInstanceId);
				value = null;
				return false;
			}

			return store.TryGetItemValue(manifest.Id, itemInstanceId, key, out value);
		}

		public bool TrySet(ulong itemInstanceId, string key, ModValue value)
		{
			if (!CanAccess("write", itemInstanceId, key))
			{
				return false;
			}

			var item = itemFacts.FindItem(itemInstanceId);
			if (item is null || item.Value.Location.Kind == ItemLocationKind.Terminal)
			{
				log.LogWarning("[Mods] {ModId} tried to write item data for unknown or terminal item {ItemId} — refused.", manifest.Id, itemInstanceId);
				return false;
			}

			return store.TrySetItemValue(manifest, itemInstanceId, key, value);
		}

		public bool TryRemove(ulong itemInstanceId, string key) =>
			CanAccess("remove", itemInstanceId, key) && store.TryRemoveItemValue(manifest, itemInstanceId, key);

		public bool TryClear(ulong itemInstanceId) =>
			CanAccess("clear", itemInstanceId, string.Empty) && store.TryClearItemValues(manifest, itemInstanceId);

		private bool CanAccess(string action, ulong itemId, string key)
		{
			if (session.Role != SessionRole.Host || !session.LocalInWorld || !store.HasWorld)
			{
				log.LogWarning("[Mods] {ModId} cannot {Action} item world state: only a host with an active CUO world can access it.", manifest.Id, action);
				return false;
			}

			if (itemId == 0)
			{
				log.LogWarning("[Mods] {ModId} tried to {Action} item state with item id 0 — refused.", manifest.Id, action);
				return false;
			}

			if ((action is "read" or "write" or "remove") && !ModStatePolicy.IsValidKey(key))
			{
				log.LogWarning("[Mods] {ModId} tried to {Action} an invalid item world-state key {Key} — refused.", manifest.Id, action, key);
				return false;
			}

			return ModPermissionGate.Try(log, manifest, ModPermission.WriteGameState);
		}
	}
}
