using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.ModEffects;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// The first concrete content binding provider: it turns
/// <see cref="IModItemDefinition"/> definitions from shared-content mods into vanilla
/// <c>ItemInfo</c> entries and, when the DTO supplies a <c>TemplateId</c>, into
/// a runtime <c>GameObject</c> template so CUO's restore/spawn paths can
/// materialize the custom item without exposing game types to mods. Static
/// registration waits for <c>Item.GlobalItems</c>; template construction uses
/// <see cref="CustomItemTemplateFactory"/> and the resolved templates are
/// served through <see cref="TryResolveTemplate"/>.
///
/// <para>
/// The two behaviour delegates the GAME calls are installed on every item built
/// here, because it calls them with no null check at all: <c>Body.UseItem</c> runs
/// <c>ItemInfo.useAction</c> behind the item's own <c>usable</c> flag, and the wound
/// view runs <c>ItemInfo.useLimbAction</c> behind <c>usableOnLimb</c>. Both installed
/// delegates are <see cref="ItemActionInvoker"/>: each resolves the action the item's
/// OWNER registered through <see cref="IModItemActions"/> at call time, and where
/// none is registered the gesture still completes and says so — the inert outcome
/// <c>mod-declared-behaviour-with-no-function.md</c> settled, which is now the "no
/// action registered" path rather than the only path.
/// </para>
///
/// <para>
/// It is also a <see cref="ICraftingQualitySource"/>: the crafting-quality labels
/// its accepted definitions declare are written into the vanilla
/// <c>ItemInfo.qualities</c> — the field the game's own recipe matcher reads —
/// and reported to the recipe provider, which validates quality references
/// against them.
/// </para>
/// </summary>
public sealed class GameAdapterItemContentProvider(
	ILogger<GameAdapterItemContentProvider> log,
	ModItemEffectStore itemEffectStore,
	ISessionControl session,
	GameAdapterLiquidContentProvider liquids) : IContentBindingProvider, ICuoService, ICraftingQualitySource, IInjectedItemQuery
{
	private readonly ContentSprites _sprites = new(log, usedByBreakParticles: true);
	private readonly ILogger<GameAdapterItemContentProvider> _log = log;
	private readonly ModItemEffectStore _itemEffectStore = itemEffectStore;
	private readonly ItemActionInvoker _actionInvoker = new(itemEffectStore, session, log);
	private readonly Dictionary<string, IModItemDefinition> _definitions = [];
	private readonly Dictionary<string, GameObject> _templates = [];
	private readonly HashSet<string> _templateFailures = [];
	private readonly HashSet<string> _lootPoolIds = [];
	private readonly Dictionary<string, ItemInfo> _injected = [];
	private readonly HashSet<string> _collisions = [];
	private readonly Dictionary<string, string?> _namespaces = [];
	private readonly Dictionary<ModItemDropSource, HashSet<string>> _dropSourceSeeded = [];
	private Dictionary<string, List<string>>? _lastLootPool;

	private static readonly ModItemDropSource[] SingleDropSources =
	[
		ModItemDropSource.Corpse,
		ModItemDropSource.MedicalCrate,
		ModItemDropSource.FoodCrate,
		ModItemDropSource.ContainerCrate,
		ModItemDropSource.Trader1,
		ModItemDropSource.Trader2,
		ModItemDropSource.Trader3,
		ModItemDropSource.DropCapsule,
		ModItemDropSource.CapsuleContainer
	];

	/// <inheritdoc />
	public string Kind => ModContentKind.Item;

	/// <inheritdoc />
	public bool TryBind(ModContentRegistration registration)
	{
		if (registration.Definition is not IModItemDefinition definition)
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} claims kind {Kind} but is a {Type}, not an {Expected} — refused.",
				registration.ModId, registration.Definition.Id, registration.Definition.Kind,
				registration.Definition.GetType().Name, nameof(IModItemDefinition));
			return false;
		}

		var id = registration.Definition.Id;
		if (string.IsNullOrWhiteSpace(id))
		{
			_log.LogWarning("[ItemContent] {ModId} registered an item with an empty id — refused.", registration.ModId);
			return false;
		}

		if (_definitions.ContainsKey(id))
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} is already registered by another item-content provider/definition — refused.",
				registration.ModId, id);
			return false;
		}

		if (definition.WorldSpawnPerChunk is { } perChunk
			&& (float.IsNaN(perChunk) || float.IsInfinity(perChunk) || perChunk < 0f))
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} has invalid WorldSpawnPerChunk {PerChunk} — refused.",
				registration.ModId, id, perChunk);
			return false;
		}

		if (!CustomItemBehaviorValidator.Validate(registration.ModId, id, definition, _log))
		{
			return false;
		}

		var qualities = ModDeclarationCollections.OrEmpty(definition.Qualities);
		if (!CraftingQualityDeclarations.IsValid(qualities, out var rejectedQuality))
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} declares crafting quality '{Quality}' without a canonical namespace:label id — refused.",
				registration.ModId, id, rejectedQuality);
			return false;
		}

		_definitions.Add(id, definition);
		_sprites.Bind(registration);
		_namespaces.Add(id, registration.Namespace);
		if (qualities.Count > 0)
		{
			_log.LogInformation(
				"[ItemContent] {ModId}/{Id} provides crafting qualities {Qualities}.",
				registration.ModId, id, string.Join(", ", qualities.Select(quality => quality.Id)));
		}

		_log.LogInformation(
			"[ItemContent] accepted {ModId}/{Id} (schema {SchemaVersion}); injection waits for the vanilla item table.",
			registration.ModId, id, registration.Definition.SchemaVersion);

		// A wearable declaration the game's own placement cannot resolve is registered
		// WITHOUT the wearable flag: Body.WearWearable resolves the declared limb name
		// with Body.LimbByName (Body.cs:1493) and dereferences the result on the next
		// line, so the flag alone would throw inside the game instead of putting the
		// garment on a body part.
		if (definition.Wearable is { } declaredWearable && !WearableDeclaration.HasPlacement(declaredWearable))
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} declares Wearable without a limb name and a wear slot — the item is registered but cannot be worn: the game's own wear flow resolves the declared limb and has nothing to resolve here.",
				registration.ModId, id);
		}

		// Conditions gate a decay that only a positive DecayMinutes starts, so declaring
		// them without one is a declaration nothing can act on. The item is still a valid
		// item, so it is registered and reported rather than refused — the same
		// materialize-and-report shape the wearable half above uses.
		if (definition.DecayConditions != ModItemDecayCondition.None && definition.DecayMinutes <= 0f)
		{
			_log.LogWarning(
				"[ItemContent] {ModId}/{Id} declares DecayConditions {Conditions} with no positive DecayMinutes — the item is registered but never decays, so the conditions gate nothing.",
				registration.ModId, id, definition.DecayConditions);
		}

		return true;
	}

	/// <inheritdoc />
	public bool TryGetInjectedNamespace(string path, out string? contentNamespace)
	{
		contentNamespace = null;
		return IsInjected(path)
			&& _namespaces.TryGetValue(path, out contentNamespace);
	}

	/// <inheritdoc />
	public bool ProvidesQuality(string qualityId, float requiredAmount) =>
		_definitions.Any(pair => !_collisions.Contains(pair.Key) && !Item.GlobalItems.ContainsKey(pair.Key)
			&& ModDeclarationCollections.OrEmpty(pair.Value.Qualities).Any(label =>
				CraftingQualityDeclarations.GameLabel(label.Id) == qualityId
				&& CraftingQualityDeclarations.ReachableAmount(label.Amount) >= requiredAmount));

	/// <summary>
	/// Names a declared behaviour this mod copy has no function for, at the moment the
	/// definition enters the game's own item table — the item side's counterpart of the
	/// liquid provider's own report. The two halves are asked SEPARATELY on purpose: a
	/// general "is this item registered" question would pass a definition that declares
	/// usability while its mod registered only the limb half, and the player would use
	/// an item that does nothing with no line saying so.
	///
	/// <para>
	/// It runs here rather than in <see cref="TryBind"/> because a mod registers its
	/// content first and its action second — the registration rail requires that order —
	/// so only the injection frame is late enough to see both.
	/// </para>
	/// </summary>
	private void ReportUnregisteredActions(string id, IModItemDefinition definition)
	{
		if ((definition.Usable || definition.UsableWithLmb)
			&& definition.Tool is null
			&& definition.Gun is null
			&& !_itemEffectStore.HasUse(id))
		{
			_log.LogWarning(
				"[ItemContent] {Id} declares Usable/UsableWithLmb and carries no Tool or Gun behaviour, and no mod registered a use action for it — using the item will do nothing. Register one through IModItemActions in Bind.",
				id);
		}

		if (definition.UsableOnLimb && !_itemEffectStore.HasLimbUse(id))
		{
			_log.LogWarning(
				"[ItemContent] {Id} declares UsableOnLimb and no mod registered a limb action for it — applying the item to a limb will do nothing. Register one through IModItemActions in Bind.",
				id);
		}
	}

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
		if (Item.GlobalItems is null) // static game table not ready yet
		{
			return;
		}

		foreach (var pair in _definitions)
		{
			if (!Item.GlobalItems.ContainsKey(pair.Key))
			{
				var initialLiquid = string.Empty;
				if (pair.Value is IModLiquidVessel { InitialLiquidAmount: > 0f } vessel)
				{
					if (Liquids.Registry is null)
					{
						continue;
					}

					if (!CraftingReference.TryResolve(vessel.InitialLiquidId, true, liquids, out initialLiquid))
					{
						if (_collisions.Add(pair.Key))
						{
							_log.LogWarning("[ItemContent] {Id} cannot resolve initial liquid {Liquid}.", pair.Key, vessel.InitialLiquidId);
						}

						continue;
					}
				}

				var info = ModItemInfoFactory.Build(pair.Key, pair.Value, _actionInvoker, initialLiquid);
				Item.GlobalItems.Add(pair.Key, info);
				_injected[pair.Key] = info;
				_collisions.Remove(pair.Key);
				ReportUnregisteredActions(pair.Key, pair.Value);
				_log.LogInformation(
					"[ItemContent] injected {Id} into Item.GlobalItems ({QualityCount} crafting qualities).",
					pair.Key, ModDeclarationCollections.OrEmpty(pair.Value.Qualities).Count);
			}
			else if (!IsInjected(pair.Key))
			{
				if (!_collisions.Add(pair.Key))
				{
					continue;
				}

				// The id already belongs to the vanilla table: the mod copy is
				// accepted as a definition but never injected, so the vanilla
				// entry (and its casualties_unknown:<id> resource id) stays authoritative. A label
				// this definition declared is therefore provided by nothing, which
				// is said out loud here because a recipe requiring it can never be
				// crafted (the ticket records that as a limit).
				_log.LogWarning(
					"[ItemContent] {Id} already exists in the vanilla item table — the mod definition is not injected.",
					pair.Key);
				var qualities = ModDeclarationCollections.OrEmpty(pair.Value.Qualities);
				if (qualities.Count > 0)
				{
					_log.LogWarning(
						"[ItemContent] {Id} is not injected, so the crafting quality it declares ({Quality}) is not provided by it.",
						pair.Key, string.Join(", ", qualities.Select(quality => quality.Id)));
				}

				continue;
			}

			EnsureTemplate(pair.Key, pair.Value);
			EnsureLootPool(pair.Key, pair.Value);
			EnsureDropSources(pair.Key, pair.Value);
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
		_definitions.Clear();
	}

	/// <summary>
	/// Resolve a custom runtime item template. Returns false when the id has no
	/// template (either the DTO did not request one or the build failed).
	/// </summary>
	internal bool TryResolveTemplate(string id, out GameObject? template)
	{
		if (!IsInjected(id))
		{
			template = null;
			return false;
		}

		if (_templates.TryGetValue(id, out var cached) && cached != null) // Unity object — ==
		{
			template = cached;
			return true;
		}

		if (_templates.Remove(id))
		{
			_log.LogDebug("[ItemContent] removed a destroyed runtime template for {Id}.", id);
		}

		template = null;
		return false;
	}

	/// <summary>
	/// Snapshot every accepted item definition with a positive
	/// <c>WorldSpawnPerChunk</c> in stable id order for deterministic world-gen
	/// distribution. Both sides must iterate the same set in the same order when
	/// consuming the shared generation random stream.
	/// </summary>
	internal IReadOnlyList<KeyValuePair<string, IModItemDefinition>> GetDefinitionsForWorldSpawn() =>
		[.. _definitions
			.Where(pair => pair.Value.WorldSpawnPerChunk is > 0f)
			.OrderBy(pair => pair.Key, StringComparer.Ordinal)];

	/// <summary>
	/// The mod-owned item ids this provider actually injected into the vanilla
	/// item table. The vanilla resource-id source excludes them so a custom item
	/// is addressable only through its own namespace, never as <c>casualties_unknown:&lt;id&gt;</c>.
	/// A mod definition whose id already exists in the vanilla table is never
	/// injected, so it is not listed here (the vanilla <c>casualties_unknown:&lt;id&gt;</c> stays
	/// authoritative).
	/// </summary>
	internal IReadOnlyCollection<string> InjectedItemIds => [.. _injected.Keys.Where(IsInjected)];

	public bool IsInjected(string bareId) => _injected.TryGetValue(bareId, out var injected)
		&& Item.GlobalItems is { } table && table.TryGetValue(bareId, out var current) && ReferenceEquals(current, injected);

	public bool IsInjected(ModContentRegistration registration) =>
		_definitions.TryGetValue(registration.Definition.Id, out var definition)
		&& ReferenceEquals(definition, registration.Definition) && IsInjected(definition.Id);

	internal IModItemPower? Power(string id) =>
		IsInjected(id) && _definitions.TryGetValue(id, out var definition) ? definition as IModItemPower : null;

	internal bool ReportsWear(string id) => IsInjected(id) && _definitions.TryGetValue(id, out var definition)
		&& definition is IModItemFlags { ReportsWear: true };

	/// <summary>
	/// Add a bound custom item to the vanilla category loot pool so corpses,
	/// building-entity guaranteed drops, traders and dev-console spawners see it
	/// the same way they see vanilla items. The game builds the pool once from
	/// <c>Item.GlobalItems</c>, so items bound after that call must be injected
	/// here; re-injection is idempotent and a replaced pool is re-seeded. A
	/// positive <c>WorldSpawnPerChunk</c> opts the item out of the generic
	/// category pool (it appears only as a world spawn), matching CUCoreLib's
	/// fallback rule.
	/// </summary>
	private void EnsureLootPool(string id, IModItemDefinition definition)
	{
		var pool = ItemLootPool.pool;
		if (!ReferenceEquals(_lastLootPool, pool))
		{
			_lastLootPool = pool;
			_lootPoolIds.Clear();
			_dropSourceSeeded.Clear();
		}

		if (pool is null)
		{
			return;
		}

		if (definition.WorldSpawnPerChunk is > 0f || definition.DropSources is not null)
		{
			// The game's own ItemLootPool.InitializePool rebuilds from
			// Item.GlobalItems and would otherwise place an explicit-source or
			// world-spawn-only item into its vanilla category. Remove that
			// generic entry so the authored source selections stay authoritative.
			RemoveFromLootCategory(pool, definition.Category ?? string.Empty, id);
			return;
		}

		if (_lootPoolIds.Contains(id))
		{
			return;
		}

		var category = definition.Category ?? string.Empty;
		if (string.IsNullOrWhiteSpace(category) || string.Equals(category, "nospawn", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		if (!pool.TryGetValue(category, out var entries))
		{
			entries = [];
			pool.Add(category, entries);
		}

		if (entries.Contains(id))
		{
			_lootPoolIds.Add(id);
			return;
		}

		var frequency = Math.Max(0, definition.SpawnFrequency);
		for (var i = 0; i < frequency; i++)
		{
			entries.Add(id);
		}

		_lootPoolIds.Add(id);
		_log.LogInformation("[ItemContent] added {Id} to loot category {Category} (frequency {Frequency}).",
			id, category, frequency);
	}

	/// <summary>
	/// Add a bound custom item to the explicit fixed drop-source pools selected
	/// by the mod. Each active source gets its own synthetic <c>ItemLootPool</c>
	/// category (not a vanilla category), so corpse/crate/trader patches can opt
	/// that source into the existing vanilla loot machinery without exposing a
	/// game type to mods. The item is deliberately NOT added to its generic
	/// category pool when a mod explicitly chooses fixed sources.
	/// </summary>
	private void EnsureDropSources(string id, IModItemDefinition definition)
	{
		if (definition.DropSources is not { } sources)
		{
			return;
		}

		var pool = ItemLootPool.pool;
		if (pool is null)
		{
			return;
		}

		var frequency = Math.Max(0, definition.SpawnFrequency);
		if (frequency <= 0 || sources == ModItemDropSource.None)
		{
			return;
		}

		foreach (var source in SingleDropSources)
		{
			if ((sources & source) == 0)
			{
				continue;
			}

			var category = GetDropSourceCategory(source);
			if (string.IsNullOrEmpty(category))
			{
				continue;
			}

			if (!_dropSourceSeeded.TryGetValue(source, out var seeded))
			{
				seeded = [];
				_dropSourceSeeded.Add(source, seeded);
			}

			if (seeded.Contains(id))
			{
				continue;
			}

			if (!pool.TryGetValue(category, out var entries))
			{
				entries = [];
				pool.Add(category, entries);
			}

			for (var i = 0; i < frequency; i++)
			{
				entries.Add(id);
			}

			seeded.Add(id);
			_log.LogInformation("[ItemContent] added {Id} to fixed drop source {Source} (frequency {Frequency}).",
				id, source, frequency);
		}
	}

	/// <summary>
	/// Resolve the synthetic loot-pool category that holds items for a single
	/// fixed drop source. Returns false when no items have been registered for
	/// that source (or the pool is not ready).
	/// </summary>
	internal bool TryGetDropSourceCategory(ModItemDropSource source, out string category)
	{
		category = GetDropSourceCategory(source);
		if (string.IsNullOrEmpty(category))
		{
			return false;
		}

		var pool = ItemLootPool.pool;
		if (pool is null || !pool.TryGetValue(category, out var entries) || entries.Count == 0)
		{
			return false;
		}

		return true;
	}

	private static void RemoveFromLootCategory(
		Dictionary<string, List<string>> pool,
		string category,
		string id)
	{
		if (string.IsNullOrWhiteSpace(category) || !pool.TryGetValue(category, out var entries))
		{
			return;
		}

		entries.RemoveAll(entry => string.Equals(entry, id, StringComparison.Ordinal));
	}

	private static string GetDropSourceCategory(ModItemDropSource source) =>
		source switch
		{
			ModItemDropSource.Corpse => "cuo_drop_corpse",
			ModItemDropSource.MedicalCrate => "cuo_drop_medical_crate",
			ModItemDropSource.FoodCrate => "cuo_drop_food_crate",
			ModItemDropSource.ContainerCrate => "cuo_drop_container_crate",
			ModItemDropSource.Trader1 => "cuo_drop_trader1",
			ModItemDropSource.Trader2 => "cuo_drop_trader2",
			ModItemDropSource.Trader3 => "cuo_drop_trader3",
			ModItemDropSource.DropCapsule => "cuo_drop_capsule",
			ModItemDropSource.CapsuleContainer => "cuo_drop_capsule_container",
			_ => string.Empty
		};

	private void EnsureTemplate(string id, IModItemDefinition definition)
	{
		if (string.IsNullOrWhiteSpace(definition.TemplateId) || _templates.ContainsKey(id))
		{
			return;
		}

		if (_templateFailures.Contains(id))
		{
			return;
		}

		if (Resources.Load<GameObject>(id) != null) // Unity object — ==; a vanilla prefab already exists, never shadow it
		{
			_log.LogDebug("[ItemContent] {Id} resolves as a vanilla prefab; no runtime template is built.", id);
			return;
		}

		var template = CustomItemTemplateFactory.Create(id, definition, _sprites, _log);
		if (template is null)
		{
			_templateFailures.Add(id);
			_log.LogWarning("[ItemContent] no runtime template was built for {Id}.", id);
			return;
		}

		_templates.Add(id, template);
		_log.LogInformation(
			"[ItemContent] built runtime template for {Id} (base {TemplateId}, components {ComponentCount}).",
			id, definition.TemplateId, ModDeclarationCollections.OrEmpty(definition.SpawnComponents).Count);
	}

}
