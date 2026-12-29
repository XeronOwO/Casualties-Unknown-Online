using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Builds the in-memory GameObject template for a custom building definition.
/// The template clones a vanilla prefab or builds a static sprite-backed object,
/// names it for the custom building id, applies optional <c>BuildingEntity</c> field
/// overrides, and attaches the requested mod component types. The template
/// stays inactive and is cached by
/// <see cref="GameAdapterBuildingContentProvider"/>; every materialization path
/// instantiates this template instead of a resource the game never shipped.
/// </summary>
internal static class CustomBuildingTemplateFactory
{
	private static GameObject? CreateBase(string id, IModBuildingDefinition definition, ContentSprites sprites, ILogger log)
	{
		if (definition is IModBuildingVisual { SpritePath.Length: > 0 } visual)
		{
			var sprite = sprites.Load(id, visual.SpritePath);
			if (sprite == null)
			{
				log.LogWarning("[BuildingContent] cannot load the sprite for {Id}.", id);
				return null;
			}
			// Layer 10 is selectable without joining the ground collision mask.
			var layer = visual.Solid ? LayerMask.NameToLayer("Ground") : 10;
			if (layer < 0)
			{
				log.LogWarning("[BuildingContent] no ground layer for {Id}.", id);
				return null;
			}
			var root = new GameObject(id);
			root.SetActive(false);
			root.layer = layer;
			root.AddComponent<SpriteRenderer>().sprite = sprite;
			root.AddComponent<BoxCollider2D>().size = sprite.bounds.size;
			root.AddComponent<BuildingEntity>();
			return root;
		}

		var templateId = definition.TemplateId;
		if (string.IsNullOrWhiteSpace(templateId))
		{
			return null;
		}

		var basePrefab = Resources.Load<GameObject>(templateId);
		if (basePrefab == null) // Unity object — ==
		{
			log.LogWarning(
				"[BuildingContent] cannot build runtime template {Id}: base prefab {Template} was not found.",
				id, templateId);
			return null;
		}

		return Object.Instantiate(basePrefab) as GameObject;
	}

	internal static GameObject? Create(string id, IModBuildingDefinition definition, ContentSprites sprites, ILogger log)
	{
		var template = CreateBase(id, definition, sprites, log);
		if (template == null) // Unity object — ==
		{
			return null;
		}

		template.name = id;
		template.SetActive(false);
		template.AddComponent<CustomBuildingTemplateMarker>();
		Object.DontDestroyOnLoad(template);

		var building = template.GetComponent<BuildingEntity>();
		if (building == null) // Unity object — ==
		{
			Object.Destroy(template);
			log.LogWarning(
				"[BuildingContent] cannot build runtime template {Id}: base prefab {Template} has no BuildingEntity component.",
				id, definition.TemplateId);
			return null;
		}

		building.id = id;

		if (definition.Health is not null)
		{
			building.health = definition.Health.Value;
		}

		if (definition.RequireGround is not null)
		{
			building.requireGround = definition.RequireGround.Value;
		}

		if (definition.Animal is not null)
		{
			building.animal = definition.Animal.Value;
		}

		if (definition.CantHit is not null)
		{
			building.cantHit = definition.CantHit.Value;
		}

		if (definition.Metallic is not null)
		{
			building.metallic = definition.Metallic.Value;
		}

		if (definition.IgnoreBodyOptimize is not null)
		{
			building.ignoreBodyOptimize = definition.IgnoreBodyOptimize.Value;
		}

		if (definition.DropChanceMultiplier is not null)
		{
			building.dropChanceMultiplier = definition.DropChanceMultiplier.Value;
		}

		if (definition.GuaranteedDropAmount is not null)
		{
			building.guaranteedDropAmount = definition.GuaranteedDropAmount.Value;
		}

		building.itemsDropOnDestroy = ToItemDrops(ModDeclarationCollections.OrEmpty(definition.DropOnDestroy));
		building.alwaysDrop = ToItemDrops(ModDeclarationCollections.OrEmpty(definition.AlwaysDrop));
		building.itemCategoriesToAdd = ToItemCategories(ModDeclarationCollections.OrEmpty(definition.ItemCategoriesToAdd));

		CustomComponentAttach.Attach(template, ModDeclarationCollections.OrEmpty(definition.SpawnComponents), log, "BuildingContent");
		return template;
	}

	private static ItemDrop[] ToItemDrops(IEnumerable<IModBuildingDrop> drops)
	{
		var result = new List<ItemDrop>();
		foreach (var drop in drops)
		{
			if (drop is null || string.IsNullOrWhiteSpace(drop.ItemId))
			{
				continue;
			}

			result.Add(new ItemDrop
			{
				id = drop.ItemId,
				chance = Mathf.Clamp01(drop.Chance),
				conditionMin = Mathf.Clamp01(drop.MinCondition),
				conditionMax = Mathf.Clamp01(drop.MaxCondition)
			});
		}

		return [.. result];
	}

	private static string[] ToItemCategories(IEnumerable<string> categories)
	{
		var result = new List<string>();
		foreach (var category in categories)
		{
			if (!string.IsNullOrWhiteSpace(category))
			{
				result.Add(category);
			}
		}

		return [.. result];
	}
}
