using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// The building content binding provider: it turns
/// <see cref="IModBuildingDefinition"/> definitions from shared-content mods into
/// runtime <c>BuildingEntity</c> prefab templates so CUO's existing
/// <c>EntitySpawned</c> channel can materialize the custom building without
/// exposing game types to mods. Template construction uses
/// <see cref="CustomBuildingTemplateFactory"/> and the resolved templates are
/// served through <see cref="TryResolveTemplate"/>.
/// </summary>
public sealed class GameAdapterBuildingContentProvider(
	ILogger<GameAdapterBuildingContentProvider> log,
	ModBuildingRuntimeStore buildingRuntime) : IContentBindingProvider, ICuoService
{
	private readonly ILogger<GameAdapterBuildingContentProvider> _log = log;
	private readonly ModBuildingRuntimeStore _buildingRuntime = buildingRuntime;
	private readonly ContentSprites _sprites = new(log, usedByBreakParticles: true);
	private readonly Dictionary<string, IModBuildingDefinition> _definitions = [];
	private readonly Dictionary<string, string> _owners = [];
	private readonly Dictionary<string, GameObject> _templates = [];
	private readonly HashSet<string> _templateFailures = [];
	private readonly HashSet<string> _vanillaIds = [];
	private readonly HashSet<string> _prefabHookFailures = [];
	private readonly HashSet<string> _instanceHookFailures = [];

	/// <inheritdoc />
	public string Kind => ModContentKind.Building;

	/// <inheritdoc />
	public bool TryBind(ModContentRegistration registration)
	{
		if (registration.Definition is not IModBuildingDefinition definition)
		{
			_log.LogWarning(
				"[BuildingContent] {ModId}/{Id} claims kind {Kind} but is a {Type}, not an {Expected} — refused.",
				registration.ModId, registration.Definition.Id, registration.Definition.Kind,
				registration.Definition.GetType().Name, nameof(IModBuildingDefinition));
			return false;
		}

		var id = registration.Definition.Id;
		if (string.IsNullOrWhiteSpace(id))
		{
			_log.LogWarning("[BuildingContent] {ModId} registered a building with an empty id — refused.", registration.ModId);
			return false;
		}

		if (definition is IModBuildingVisual { SpritePath.Length: > 0 } visual)
		{
			if (!string.IsNullOrWhiteSpace(definition.TemplateId)
				|| definition.Health is not (>= 0.5f and <= float.MaxValue)
				|| !ModSprite.TryParseEmbedded(visual.SpritePath, out var name, out _)
				|| registration.OwnerAssembly is not { } owner || ModPngResource.Read(owner, name) is null)
			{
				_log.LogWarning(
					"[BuildingContent] {ModId}/{Id} requires an embedded sprite from its owner, finite health >= 0.5 and no base prefab.",
					registration.ModId, id);
				return false;
			}
		}
		else if (string.IsNullOrWhiteSpace(definition.TemplateId))
		{
			_log.LogWarning(
				"[BuildingContent] {ModId}/{Id} requires either a TemplateId or an embedded sprite.",
				registration.ModId, id);
			return false;
		}

		if (_definitions.ContainsKey(id))
		{
			_log.LogWarning(
				"[BuildingContent] {ModId}/{Id} is already registered by another building-content provider/definition — refused.",
				registration.ModId, id);
			return false;
		}

		if (!ValidateWorldGen(registration.ModId, id, definition)
			|| !ValidateDrops(registration.ModId, id, definition))
		{
			return false;
		}

		_definitions.Add(id, definition);
		_owners.Add(id, registration.ModId);
		_sprites.Bind(registration);
		_log.LogInformation(
			"[BuildingContent] accepted {ModId}/{Id} (schema {SchemaVersion}); template construction waits for the first update.",
			registration.ModId, id, registration.Definition.SchemaVersion);
		return true;
	}

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
		// Vanilla building prefabs live in the game world scene; building a
		// template before that scene exists would permanently record a fake
		// "missing prefab" failure. Wait for the world object before resolving.
		if (WorldGeneration.world is null)
		{
			return;
		}

		foreach (var pair in _definitions.ToArray())
		{
			EnsureTemplate(pair.Key, pair.Value);
		}
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
		foreach (var template in _templates.Values)
		{
			if (template != null)
			{
				Object.Destroy(template);
			}
		}
		_templates.Clear();
		_sprites.Dispose();
	}

	internal bool OwnsTemplate(ModContentRegistration registration) =>
		_owners.TryGetValue(registration.Definition.Id, out var owner) && owner == registration.ModId
		&& TryResolveTemplate(registration.Definition.Id, out _);

	/// <summary>
	/// Resolve a custom runtime building template. Returns false when the id has
	/// no template (either the DTO did not request one or the build failed).
	/// </summary>
	internal bool TryResolveTemplate(string id, out GameObject? template)
	{
		if (_templates.TryGetValue(id, out var cached) && cached != null) // Unity object — ==
		{
			template = cached;
			return true;
		}

		if (_templates.Remove(id))
		{
			_log.LogDebug("[BuildingContent] removed a destroyed runtime template for {Id}.", id);
		}

		template = null;
		return false;
	}

	/// <summary>
	/// Snapshot every accepted building definition with automatic world
	/// generation enabled, in stable id order for deterministic distribution.
	/// Both sides must iterate the same set in the same order when consuming the
	/// shared generation random stream.
	/// </summary>
	internal IReadOnlyList<KeyValuePair<string, IModBuildingDefinition>> GetDefinitionsForWorldGen() =>
		[.. _definitions
			.Where(pair => pair.Value.GenerationStyle != ModBuildingGenerationStyle.None
				&& (pair.Value.SpawnMinPerChunk is > 0f || pair.Value.SpawnMaxPerChunk is > 0f))
			.OrderBy(pair => pair.Key, StringComparer.Ordinal)];

	private bool ValidateWorldGen(string modId, string id, IModBuildingDefinition definition)
	{
		foreach (var (label, value) in new[]
		{
			("SpawnMinPerChunk", definition.SpawnMinPerChunk),
			("SpawnMaxPerChunk", definition.SpawnMaxPerChunk),
			("SurfaceOffset", definition.SurfaceOffset)
		})
		{
			if (value is { } number && (float.IsNaN(number) || float.IsInfinity(number) || number < 0f))
			{
				LogInvalidField(modId, id, label, number);
				return false;
			}
		}

		if (definition.SpawnMinPerChunk is { } min && definition.SpawnMaxPerChunk is { } max && min > max)
		{
			LogInvalidField(modId, id, "SpawnMinPerChunk > SpawnMaxPerChunk", max);
			return false;
		}

		return true;
	}

	private bool ValidateDrops(string modId, string id, IModBuildingDefinition definition)
	{
		foreach (var drop in ModDeclarationCollections.OrEmpty(definition.DropOnDestroy))
		{
			if (!IsValidDrop(drop))
			{
				LogInvalidField(modId, id, "DropOnDestroy", 0f);
				return false;
			}
		}

		foreach (var drop in ModDeclarationCollections.OrEmpty(definition.AlwaysDrop))
		{
			if (!IsValidDrop(drop))
			{
				LogInvalidField(modId, id, "AlwaysDrop", 0f);
				return false;
			}
		}

		return true;
	}

	private static bool IsValidDrop(IModBuildingDrop? drop)
	{
		if (drop is null || string.IsNullOrWhiteSpace(drop.ItemId))
		{
			return false;
		}

		if (float.IsNaN(drop.Chance) || float.IsInfinity(drop.Chance) || drop.Chance < 0f || drop.Chance > 1f)
		{
			return false;
		}

		if (drop.MinCondition < 0f || drop.MinCondition > 1f
			|| drop.MaxCondition < 0f || drop.MaxCondition > 1f
			|| drop.MinCondition > drop.MaxCondition)
		{
			return false;
		}

		return true;
	}

	private void LogInvalidField(string modId, string id, string field, float value)
	{
		_log.LogWarning("[BuildingContent] {ModId}/{Id} has invalid {Field} {Value} — refused.",
			modId, id, field, value);
	}

	private void EnsureTemplate(string id, IModBuildingDefinition definition)
	{
		if (_templates.ContainsKey(id) || _templateFailures.Contains(id) || _vanillaIds.Contains(id))
		{
			return;
		}

		if (Resources.Load<GameObject>(id) != null) // Unity object — ==; a vanilla prefab already exists, never shadow it
		{
			_vanillaIds.Add(id);
			_log.LogDebug("[BuildingContent] {Id} resolves as a vanilla prefab; no runtime template is built.", id);
			return;
		}

		var template = CustomBuildingTemplateFactory.Create(id, definition, _sprites, _log);
		if (template is null)
		{
			_templateFailures.Add(id);
			_log.LogWarning("[BuildingContent] no runtime template was built for {Id}.", id);
			return;
		}

		ApplyPrefabHook(id, definition.TemplateId, template);
		_templates.Add(id, template);
		ApplyLocale(id, definition);
		_log.LogInformation(
			"[BuildingContent] built runtime template for {Id} (base {TemplateId}, components {ComponentCount}).",
			id, definition.TemplateId, ModDeclarationCollections.OrEmpty(definition.SpawnComponents).Count);
	}

	internal void ApplyInstanceHook(string id, GameObject instance)
	{
		if (instance == null
			|| instance.GetComponent<CustomBuildingTemplateMarker>() == null // Unity object — ==
			|| !_owners.TryGetValue(id, out var owner)
			|| _instanceHookFailures.Contains(id))
		{
			return;
		}

		if (!_buildingRuntime.TryGetInstanceHook(owner, id, out var hook) || hook is null)
		{
			return;
		}

		_definitions.TryGetValue(id, out var definition);
		var transform = instance.transform;
		var request = new ModBuildingInstanceRequest
		{
			BuildingId = id,
			TemplateId = definition?.TemplateId ?? "",
			X = transform.position.x,
			Y = transform.position.y,
			Rotation = transform.eulerAngles.z
		};

		try
		{
			var components = hook(request);
			if (components is null)
			{
				return;
			}

			AttachHookComponents(owner, id, "instance", instance, components);
		}
		catch (Exception e)
		{
			_instanceHookFailures.Add(id);
			_log.LogWarning(e, "[BuildingContent] instance hook for {ModId}/{Id} threw — instance hook disabled.", owner, id);
		}
	}

	private void ApplyPrefabHook(string id, string templateId, GameObject template)
	{
		if (!_owners.TryGetValue(id, out var owner) || _prefabHookFailures.Contains(id))
		{
			return;
		}

		if (!_buildingRuntime.TryGetPrefabHook(owner, id, out var hook) || hook is null)
		{
			return;
		}

		var request = new ModBuildingPrefabRequest
		{
			BuildingId = id,
			TemplateId = templateId
		};

		try
		{
			var components = hook(request);
			if (components is null)
			{
				return;
			}

			AttachHookComponents(owner, id, "prefab", template, components);
		}
		catch (Exception e)
		{
			_prefabHookFailures.Add(id);
			_log.LogWarning(e, "[BuildingContent] prefab hook for {ModId}/{Id} threw — prefab hook disabled.", owner, id);
		}
	}

	private void AttachHookComponents(
		string owner,
		string id,
		string phase,
		GameObject target,
		IReadOnlyList<string> components)
	{
		const int MaxHookComponents = 64;
		if (components.Count > MaxHookComponents)
		{
			_log.LogWarning(
				"[BuildingContent] {ModId}/{Id} {Phase} hook returned {Count} components — only the first {Max} are attached.",
				owner, id, phase, components.Count, MaxHookComponents);
		}

		CustomComponentAttach.Attach(target, components.Take(MaxHookComponents), _log, "BuildingContent");
	}

	private static void ApplyLocale(string id, IModBuildingDefinition definition)
	{
		if (Locale.currentLang is null)
		{
			Locale.LoadLanguage();
		}

		if (Locale.currentLang is null)
		{
			return;
		}

		if (!string.IsNullOrWhiteSpace(definition.DisplayName))
		{
			Locale.currentLang.buildings[id] = definition.DisplayName;
		}

		if (!string.IsNullOrWhiteSpace(definition.Description))
		{
			Locale.currentLang.buildings[id + "dsc"] = definition.Description;
		}
	}
}
