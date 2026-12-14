using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Binds <see cref="IModLiquidTileDefinition"/> declarations from shared-content mods
/// into the vanilla world-fluid grid. Each definition receives a deterministic
/// custom world-fluid byte (starting at 8, allocated in stable id order), is
/// mapped through <c>FluidManager.WorldFluidToLiquidID</c>, and serves the
/// GameAdapter projection surfaces (water info, display colour/name, body
/// touch, drink and custom rendering). Static content is local-only: no wire,
/// no JObject snapshot, and no game/Unity type crosses Abstractions.
/// </summary>
public sealed class GameAdapterLiquidTileContentProvider(
	ILogger<GameAdapterLiquidTileContentProvider> log) : IContentBindingProvider, ICuoService
{
	private const byte FirstCustomWorldByte = 8;

	private readonly ILogger<GameAdapterLiquidTileContentProvider> _log = log;
	private readonly Dictionary<string, IModLiquidTileDefinition> _definitions = [];
	private readonly Dictionary<string, byte> _worldBytesById = [];
	private readonly Dictionary<byte, string> _idsByWorldByte = [];
	private readonly HashSet<string> _failedIds = [];
	private Language? _localized;
	private bool _summaryLogged;

	/// <inheritdoc />
	public string Kind => ModContentKind.LiquidTile;

	/// <inheritdoc />
	public bool TryBind(ModContentRegistration registration)
	{
		if (registration.Definition is not IModLiquidTileDefinition declaration)
		{
			_log.LogWarning(
				"[LiquidTileContent] {ModId}/{Id} claims kind {Kind} but is a {Type}, not an {Expected} — refused.",
				registration.ModId, registration.Definition.Id, registration.Definition.Kind,
				registration.Definition.GetType().Name, nameof(IModLiquidTileDefinition));
			return false;
		}

		var id = registration.Definition.Id;
		if (string.IsNullOrWhiteSpace(id))
		{
			_log.LogWarning("[LiquidTileContent] {ModId} registered a liquid tile with an empty id — refused.", registration.ModId);
			return false;
		}

		if (_definitions.ContainsKey(id))
		{
			_log.LogWarning(
				"[LiquidTileContent] {ModId}/{Id} is already registered by another liquid-tile content provider/definition — refused.",
				registration.ModId, id);
			return false;
		}

		var bound = Normalize(id, declaration);
		if (!TryValidateDefinition(id, bound))
		{
			return false;
		}

		_definitions.Add(id, bound);
		_localized = null;
		_log.LogInformation(
			"[LiquidTileContent] accepted {ModId}/{Id} (schema {SchemaVersion}); world-byte allocation waits for the fluid manager.",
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
		if (_definitions.Count == 0 || FluidManager.main == null) // Unity object — ==
		{
			return;
		}

		EnsureAllMappings();
		ApplyLocales();
		LogSummary();
	}

	public void Stop()
	{
		foreach (var pair in _idsByWorldByte)
		{
			if (FluidManager.WorldFluidToLiquidID.TryGetValue(pair.Key, out var current)
				&& current == _definitions[pair.Value].FillLiquidId)
			{
				FluidManager.WorldFluidToLiquidID.Remove(pair.Key);
			}
		}

		_worldBytesById.Clear();
		_idsByWorldByte.Clear();
		_failedIds.Clear();
		_localized = null;
		_summaryLogged = false;
	}

	public void Dispose() => Stop();

	/// <summary>True when at least one liquid-tile definition is bound.</summary>
	internal bool HasAny() => _definitions.Count > 0;

	/// <summary>Snapshot every accepted definition in stable id order for deterministic world generation.</summary>
	internal IReadOnlyList<KeyValuePair<string, IModLiquidTileDefinition>> GetDefinitionsForWorldGen() =>
		[.. _definitions.OrderBy(pair => pair.Key, StringComparer.Ordinal)];

	/// <summary>Resolve the stable content id to its allocated custom world-fluid byte.</summary>
	internal bool TryGetWorldByte(string id, out byte worldByte)
	{
		worldByte = 0;
		if (string.IsNullOrWhiteSpace(id) || !_worldBytesById.TryGetValue(id, out worldByte))
		{
			return false;
		}

		return true;
	}

	/// <summary>Resolve a custom world-fluid byte to its content id.</summary>
	internal bool TryGetTileId(byte worldByte, out string id)
	{
		id = "";
		return _idsByWorldByte.TryGetValue(worldByte, out id!);
	}

	/// <summary>Resolve the original typed definition by stable content id.</summary>
	internal bool TryGetDefinition(string id, out IModLiquidTileDefinition definition)
	{
		definition = null!;
		return _definitions.TryGetValue(id, out definition!);
	}

	/// <summary>Resolve a definition by its allocated custom world-fluid byte.</summary>
	internal bool TryGetDefinitionByWorldByte(byte worldByte, out IModLiquidTileDefinition definition)
	{
		definition = null!;
		return _idsByWorldByte.TryGetValue(worldByte, out var id)
			&& _definitions.TryGetValue(id, out definition!);
	}

	/// <summary>Ensure the world byte + fluid mapping exist for one definition. Returns false when no byte can be allocated.</summary>
	internal bool TryPrepareForWorldGen(string id, out byte worldByte)
	{
		worldByte = 0;
		if (!_definitions.ContainsKey(id))
		{
			return false;
		}

		EnsureAllMappings();
		return _worldBytesById.TryGetValue(id, out worldByte);
	}

	/// <summary>WaterInfo values for a custom world-fluid byte.</summary>
	internal bool TryGetWaterInfo(byte worldByte, out float buoyancy, out float drag, out int type)
	{
		buoyancy = 0f;
		drag = 0f;
		type = 0;
		if (!TryGetDefinitionByWorldByte(worldByte, out var definition))
		{
			return false;
		}

		buoyancy = definition.Buoyancy;
		drag = definition.Drag;
		type = worldByte;
		return true;
	}

	/// <summary>Display colour for a custom world-fluid byte (base liquid colour multiplied by the authored tint).</summary>
	internal bool TryGetDisplayColor(byte worldByte, out Color color)
	{
		color = Color.clear;
		if (!TryGetDefinitionByWorldByte(worldByte, out var definition))
		{
			return false;
		}

		var baseColor = Color.white;
		if (!string.IsNullOrWhiteSpace(definition.LiquidId)
			&& Liquids.Registry != null
			&& Liquids.Registry.TryGetValue(definition.LiquidId, out var liquid)
			&& liquid is not null)
		{
			baseColor = liquid.color;
		}

		color = new Color(
			Mathf.Clamp01(baseColor.r * Mathf.Clamp01(definition.TintR)),
			Mathf.Clamp01(baseColor.g * Mathf.Clamp01(definition.TintG)),
			Mathf.Clamp01(baseColor.b * Mathf.Clamp01(definition.TintB)),
			Mathf.Clamp01(baseColor.a * Mathf.Clamp01(definition.TintA)));
		return true;
	}

	/// <summary>Display name/description for a custom world-fluid byte.</summary>
	internal bool TryGetDisplayName(byte worldByte, out string name, out string description)
	{
		name = "";
		description = "";
		if (!TryGetDefinitionByWorldByte(worldByte, out var definition))
		{
			return false;
		}

		name = !string.IsNullOrWhiteSpace(definition.DisplayName)
			? definition.DisplayName
			: ResolveLiquidName(definition.LiquidId);
		description = !string.IsNullOrWhiteSpace(definition.Description)
			? definition.Description
			: ResolveLiquidDescription(definition.LiquidId);
		return true;
	}

	/// <summary>Resolve the vanilla particle-system index used to render a custom world-fluid byte.</summary>
	internal bool TryGetVisualIndex(byte worldByte, out int particleIndex)
	{
		particleIndex = 0;
		if (!TryGetDefinitionByWorldByte(worldByte, out var definition))
		{
			return false;
		}

		particleIndex = definition.VisualLiquidByte - 1;
		return true;
	}

	/// <summary>Resolve the authored drink liquid type for a custom world-fluid byte.</summary>
	internal bool TryGetDrinkLiquid(byte worldByte, out LiquidType liquidType)
	{
		liquidType = null!;
		if (!TryGetDefinitionByWorldByte(worldByte, out var definition))
		{
			return false;
		}

		if (string.IsNullOrWhiteSpace(definition.LiquidId) || Liquids.Registry == null)
		{
			return false;
		}

		return Liquids.Registry.TryGetValue(definition.LiquidId, out liquidType!);
	}

	// Native DrinkLiquid leaves oil and magma in place. Custom cells require a usable drink effect.
	internal bool ConsumesCellOnDrink(byte worldByte) =>
		worldByte is 1 or 2 or 4 or 5 or 7
		|| (TryGetDefinitionByWorldByte(worldByte, out var definition) && definition.ConsumeOnDrink
			&& TryGetDrinkLiquid(worldByte, out var type) && type.onDrink is not null);

	private void AllocateWorldByte(string id, IModLiquidTileDefinition definition)
	{
		for (var candidate = FirstCustomWorldByte; candidate < byte.MaxValue; candidate++)
		{
			if (_idsByWorldByte.ContainsKey(candidate) || FluidManager.WorldFluidToLiquidID.ContainsKey(candidate))
			{
				continue;
			}

			_worldBytesById.Add(id, candidate);
			_idsByWorldByte.Add(candidate, id);
			FluidManager.WorldFluidToLiquidID.Add(candidate, definition.FillLiquidId);
			_log.LogDebug("[LiquidTileContent] allocated world byte {WorldByte} for {Id}.", candidate, id);
			return;
		}

		_failedIds.Add(id);
		_log.LogError("[LiquidTileContent] {Id} could not allocate a custom world-fluid byte.", id);
	}

	private void EnsureAllMappings()
	{
		if (_worldBytesById.Count + _failedIds.Count == _definitions.Count)
		{
			return;
		}

		foreach (var pair in _definitions.OrderBy(p => p.Key, StringComparer.Ordinal))
		{
			if (_worldBytesById.ContainsKey(pair.Key) || _failedIds.Contains(pair.Key))
			{
				continue;
			}

			AllocateWorldByte(pair.Key, pair.Value);
		}
	}

	private void ApplyLocales()
	{
		if (Locale.currentLang is null)
		{
			Locale.LoadLanguage();
		}

		if (Locale.currentLang is null || ReferenceEquals(_localized, Locale.currentLang))
		{
			return;
		}

		_localized = Locale.currentLang;
		foreach (var pair in _definitions)
		{
			if (!string.IsNullOrWhiteSpace(pair.Value.DisplayName))
			{
				Locale.currentLang.other[pair.Key] = pair.Value.DisplayName;
			}

			if (!string.IsNullOrWhiteSpace(pair.Value.Description))
			{
				Locale.currentLang.other[pair.Key + "dsc"] = pair.Value.Description;
			}
		}
	}

	private void LogSummary()
	{
		if (_summaryLogged || _definitions.Count == 0)
		{
			return;
		}

		_summaryLogged = true;
		_log.LogInformation("[LiquidTileContent] added {Count} liquid tile definition(s).", _definitions.Count);
	}

	/// <summary>
	/// Apply the fluid grid's own defaults to one declaration. The defaults are
	/// NOT written into the object the mod handed over — a declaration is a
	/// contract the framework reads, and an implementation may compute its
	/// members — so they live on a <see cref="NormalizedLiquidTileDefinition"/>
	/// view that every reader then asks.
	/// </summary>
	private static NormalizedLiquidTileDefinition Normalize(string id, IModLiquidTileDefinition declaration)
	{
		var liquidId = string.IsNullOrWhiteSpace(declaration.LiquidId) ? id : declaration.LiquidId;
		var fillLiquidId = string.IsNullOrWhiteSpace(declaration.FillLiquidId) ? liquidId : declaration.FillLiquidId;
		var maxFloodFill = declaration.MaxFloodFill <= 0 ? 1 : declaration.MaxFloodFill;
		var visualLiquidByte = declaration.VisualLiquidByte is < 1 or >= FirstCustomWorldByte ? 1 : declaration.VisualLiquidByte;

		return new NormalizedLiquidTileDefinition(
			declaration, liquidId, fillLiquidId, maxFloodFill, visualLiquidByte, declaration.ConsumeOnDrink);
	}

	private bool TryValidateDefinition(string id, IModLiquidTileDefinition definition)
	{
		if (float.IsNaN(definition.SpawnAmount) || float.IsInfinity(definition.SpawnAmount) || definition.SpawnAmount < 0f)
		{
			_log.LogWarning("[LiquidTileContent] {Id} has invalid SpawnAmount {SpawnAmount} — refused.", id, definition.SpawnAmount);
			return false;
		}

		if (float.IsNaN(definition.Buoyancy) || float.IsInfinity(definition.Buoyancy) || definition.Buoyancy < 0f)
		{
			_log.LogWarning("[LiquidTileContent] {Id} has invalid Buoyancy {Buoyancy} — refused.", id, definition.Buoyancy);
			return false;
		}

		if (float.IsNaN(definition.Drag) || float.IsInfinity(definition.Drag) || definition.Drag < 0f || definition.Drag > 1f)
		{
			_log.LogWarning("[LiquidTileContent] {Id} has invalid Drag {Drag} — refused.", id, definition.Drag);
			return false;
		}

		if (IsInvalidFloat(definition.WetnessPerSecond)
			|| IsInvalidFloat(definition.TemperaturePerSecond)
			|| IsInvalidFloat(definition.SicknessPerSecond)
			|| IsInvalidFloat(definition.DirtynessPerSecond)
			|| IsInvalidFloat(definition.DisinfectPerSecond)
			|| IsInvalidFloat(definition.SlipPerSecond)
			|| IsInvalidFloat(definition.RagdollBarDrainPerSecond)
			|| IsInvalidFloat(definition.TintR)
			|| IsInvalidFloat(definition.TintG)
			|| IsInvalidFloat(definition.TintB)
			|| IsInvalidFloat(definition.TintA))
		{
			_log.LogWarning("[LiquidTileContent] {Id} has a non-finite float field — refused.", id);
			return false;
		}

		return true;
	}

	private static bool IsInvalidFloat(float value) => float.IsNaN(value) || float.IsInfinity(value);

	private static string ResolveLiquidName(string liquidId)
	{
		if (string.IsNullOrWhiteSpace(liquidId))
		{
			return "";
		}

		return Locale.currentLang is null ? liquidId : Locale.GetOther(liquidId);
	}

	private static string ResolveLiquidDescription(string liquidId)
	{
		if (string.IsNullOrWhiteSpace(liquidId))
		{
			return "";
		}

		return Locale.currentLang is null ? "" : Locale.GetOther(liquidId + "dsc");
	}
}
