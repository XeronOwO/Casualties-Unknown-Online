using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>Use the native spawn inventory and verify the entity ID can recreate the same root.</summary>
internal sealed class EntityPrefabCatalog(GameAdapterBuildingContentProvider buildings, ILogger<EntityPrefabCatalog> log) : IEntityPrefabQuery
{
	private (ContentId Id, string LocaleKey)[]? _native;

	public IReadOnlyList<ResourceLocationEntry> NativeEntries
	{
		get
		{
			_native ??= Discover();
			var names = Locale.currentLang?.buildings;
			return [.. _native.Select(entry => new ResourceLocationEntry(entry.Id, ModContentKind.Building,
				names != null && !string.IsNullOrEmpty(entry.LocaleKey) && names.TryGetValue(entry.LocaleKey, out var name)
					&& !string.IsNullOrWhiteSpace(name) ? name : entry.Id.Path))];
		}
	}

	public bool IsInjected(string bareId) => buildings.TryResolveTemplate(bareId, out _);

	public bool IsInjected(ModContentRegistration registration) => buildings.OwnsTemplate(registration);

	internal bool TryFind(string id, out BuildingEntity? entity)
	{
		var source = buildings.TryResolveTemplate(id, out var template) ? template : Resources.Load<GameObject>(id);
		entity = source != null ? source.GetComponent<BuildingEntity>() : null;
		return entity != null && source != null && string.Equals(id, source.name, StringComparison.OrdinalIgnoreCase)
			&& source.GetComponent<Item>() == null;
	}

	private (ContentId Id, string LocaleKey)[] Discover()
	{
		// ConsoleScript.RegisterSpawnEntities uses the same asset inventory.
		// Retain only IDs so changing language packs refreshes display names.
		var ids = new Dictionary<ContentId, string>();
		var excluded = 0;
		foreach (var source in Resources.LoadAll<GameObject>(""))
		{
			if (!source.TryGetComponent<BuildingEntity>(out var entity))
			{
				continue;
			}

			if (!ContentId.TryCreate(ContentId.BuiltInNamespace, source.name, out var id)
				|| Resources.Load<GameObject>(id.Path) != source || source.GetComponent<Item>() != null)
			{
				excluded++;
				continue;
			}
			ids[id] = entity.id;
		}

		log.LogInformation("[EntityCatalog] Found {Count} addressable native entities and skipped {Excluded} non-replayable or item roots.",
			ids.Count, excluded);
		return [.. ids.OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value))];
	}
}
