using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Log = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Item ↔ wire-form state codec: the complete item state — SavedItem fields
/// (condition/favourited/slot), the WaterContainerItem liquid stacks, the
/// [Saveable] component states and the container contents — the wire form of
/// the official save's SavedItem + component dictionaries (SaveSystem.SaveGame),
/// so a capture round-trips a restore exactly. Shared by the character-data
/// domain (save/restore) and the world-item domain (spawn/drop reports).
/// A newly created toy or can must finish its native selection before its first report.
/// </summary>
internal static class ItemStateCodec
{
	// Native use can create and auto-pick a toy before Unity invokes Start. Start draws
	// only for a negative index, then sets the sprite and sound from that one selection.
	private static readonly Lazy<Action<PlushScript>> StartPlush = new(() =>
		AccessTools.MethodDelegate<Action<PlushScript>>(AccessTools.Method(typeof(PlushScript), "Start")));

	private static Log? _log;

	private static Action<Item, string>? _refusedContentDrop;

	/// <summary>Late-bound logger (the domains pass theirs in once at startup).</summary>
	internal static void BindLog(Log log) => _log = log;

	/// <summary>
	/// Late-bound destination for a content item its container refused (user ruling 2026-10-23: it falls to the
	/// ground). Bound once at composition to the same world-item creation report the give ladder's drop rung uses;
	/// the restore functions are static and recurse several frames, so the seam is a property of the codec rather
	/// than a parameter threaded through every caller. Unbound is allowed and never destroys: the object stays
	/// where the restore put it and the warning says its creation was not reported.
	/// </summary>
	internal static void BindRefusedContentDrop(Action<Item, string> drop) => _refusedContentDrop = drop;

	/// <summary>
	/// The slot or limb the item sits in on the local body: slot indices 0..n,
	/// worn items encode the limb as -(limbIndex + 2) (the character snapshot's
	/// wear encoding, CharacterDataSync), or -1 when it is in neither (in a
	/// container, still in the world, unknown). The game's own Body.SlotOf
	/// returns 0 for "not found" (Body.cs:1333-1343) — 0 is a legal slot, so the
	/// lookup must verify identity instead of trusting the returned index.
	/// </summary>
	internal static int SlotOf(Item item)
	{
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
		if (body == null) // Unity object — ==
		{
			return -1;
		}

		for (var i = 0; i < body.slots.Length; i++)
		{
			if (body.slots[i].transform.childCount > 0
				&& body.slots[i].transform.GetChild(0).GetComponent<Item>() == item) // Unity objects — ==
			{
				return i;
			}
		}

		for (var i = 0; i < body.limbs.Length; i++)
		{
			var limb = body.limbs[i].transform;
			for (var c = 0; c < limb.childCount; c++)
			{
				if (limb.GetChild(c).GetComponent<Item>() == item) // Unity object — ==
				{
					return -(i + 2);
				}
			}
		}

		return -1;
	}

	/// <summary>Recursively captures one item: the instance id, the SavedItem
	/// fields (condition/favourited/slot), the WaterContainerItem liquid stacks,
	/// the [Saveable] component states and the container contents.</summary>
	internal static CharacterItemMsg CaptureItem(Item item, int slotIndex)
	{
		var msg = new CharacterItemMsg
		{
			InstanceId = item.GetComponent<ItemInstanceId>()?.Id ?? 0, // Unity object — ?. (0 = unbound generation-time item)
			ItemId = item.id,
			Condition = item.condition,
			SlotIndex = slotIndex,
			Favourited = item.favourited,
			Label = string.IsNullOrEmpty(item.label) ? null : item.label,
			ColorSwatch = item.colorSwatch,
			Liquids = CaptureLiquids(item),
			Components = CaptureSaveableComponents(item),
		};

		var container = item.GetComponent<Container>();
		if (container != null) // Unity object — ==
		{
			for (var i = 0; i < container.transform.childCount; i++)
			{
				var child = container.transform.GetChild(i).GetComponent<Item>();
				if (child != null && !ItemInstanceId.IsConsumed(child)) // Unity object — ==
				{
					msg.Contents.Add(CaptureItem(child, slotIndex));
				}
			}
		}

		return msg;
	}

	/// <summary>
	/// The digest form of an item — the action-report evidence: full top-level
	/// state (condition/liquids/components/favourited) but the contents as
	/// INSTANCE IDS ONLY (existence, never their state — that travels when the
	/// content itself is acted on, the recursive principle). Light on the wire
	/// and exactly the surface the host's evidence check compares. The slot
	/// rides the evidence so the host's transfer-table entry gets a real slot
	/// at pickup (a carried item's slot is its owner's local fact — the host
	/// adopts it, never corrects it).
	/// </summary>
	internal static CharacterItemMsg CaptureDigest(Item item, int slotIndex = -1)
	{
		var msg = new CharacterItemMsg
		{
			InstanceId = item.GetComponent<ItemInstanceId>()?.Id ?? 0,
			ItemId = item.id,
			Condition = item.condition,
			SlotIndex = slotIndex,
			Favourited = item.favourited,
			Label = string.IsNullOrEmpty(item.label) ? null : item.label,
			ColorSwatch = item.colorSwatch,
			Liquids = CaptureLiquids(item),
			Components = CaptureSaveableComponents(item),
		};

		var container = item.GetComponent<Container>();
		if (container != null) // Unity object — ==
		{
			for (var i = 0; i < container.transform.childCount; i++)
			{
				var child = container.transform.GetChild(i).GetComponent<Item>();
				if (child != null && !ItemInstanceId.IsConsumed(child)) // Unity object — ==
				{
					msg.Contents.Add(new CharacterItemMsg
					{
						InstanceId = child.GetComponent<ItemInstanceId>()?.Id ?? 0,
					});
				}
			}
		}

		return msg;
	}

	/// <summary>The WaterContainerItem's liquid stacks — a public field
	/// (WaterContainerItem.cs:347), read directly for the round-trip symmetry
	/// with the restore (a game rename is a compile error, not a silent drop).
	/// A prefab TEMPLATE is not an instantiated item: its stack list is null until
	/// the game's own load fills it, and `/give` captures definitions from their
	/// prefabs, so a null list is "no liquid yet", not an error.</summary>
	internal static List<LiquidStackMsg> CaptureLiquids(Item item)
	{
		var water = item.GetComponent<WaterContainerItem>();
		if (water == null) // Unity object — ==
		{
			return [];
		}

		var stacks = water.stack ?? [];
		return [.. stacks.Select(s => new LiquidStackMsg
		{
			LiquidId = s.liquidId,
			Amount = s.amount,
		})];
	}

	/// <summary>Snapshots every [Saveable] component's simple-typed state —
	/// the wire form of the official save's per-item component dictionaries —
	/// plus the state whitelist: components the official save does not persist
	/// but multiplayer syncs (CustomItemBehaviour — the flashlight's on/off
	/// state; GrapplingHook — the owner-local fired/latched/pulling visual
	/// state). Unity-reference fields are never serialized; WaterContainerItem
	/// is skipped (its state travels as Liquids).</summary>
	private static List<ComponentStateMsg> CaptureSaveableComponents(Item item)
	{
		var states = new List<ComponentStateMsg>();
		foreach (var comp in item.GetComponents<Component>())
		{
			if (comp == null) // Unity object — ==
			{
				continue;
			}

			if (comp is StartingGift gift)
			{
				gift.Capture(states);
				continue;
			}

			if (comp is ItemLock && item.transform.parent == null && WorldGeneration.world != null
				&& LayerSupplies.CanStack(WorldGeneration.world.biomeDepth, item.id))
			{
				states.Add(new ComponentStateMsg { TypeName = nameof(ItemLock) });
				continue;
			}

			var plan = ItemComponentFields.For(comp.GetType());
			if (!plan.Included)
			{
				continue;
			}

			// Metadata lookups also capture prefab assets. Never roll the template.
			if (comp is PlushScript { index: < 0 } plush && item.gameObject.scene.IsValid())
			{
				StartPlush.Value(plush);
			}
			if (comp is NonDescriptCan can && can.liquidIds is not { Count: > 0 } && item.gameObject.scene.IsValid())
			{
				CanContents.Start(can);
			}

			var fields = plan.Capture(comp);
			if (comp is CustomItemBehaviour custom)
			{
				// CustomItemBehaviour.data is object[] — not a generic saveable
				// field — but it carries persistent gameplay state (the
				// liquidcentrifuge 60 s cooldown gates its use action, and the
				// dynamite lit-fuse latch drives the pre-explosion visual).
				// Give each an explicit wire face as a synthetic component field.
				var dataState = CustomItemDataState.CaptureLiquidCentrifugeCooldown(item.id, custom.data);
				if (dataState != null)
				{
					fields.Add(dataState);
				}

				var dynamiteFuse = CustomItemDataState.CaptureDynamiteFuse(item.id, custom.data);
				if (dynamiteFuse != null)
				{
					fields.Add(dynamiteFuse);
				}
			}

			states.Add(new ComponentStateMsg { TypeName = comp.GetType().Name, Fields = fields });
		}

		return states;
	}

	/// <summary>Restores one item (recursively) and hands it to the slot — with the game's own restore semantics
	/// (SaveSystem.cs:304-329): a non-empty slot takes the item into its container instead of failing. The
	/// materialization half is <see cref="MaterializeItem"/>, shared with the placement that decides where an item
	/// goes only after the body's own rules have been asked.</summary>
	internal static void RestoreItem(CharacterItemMsg itemData, Body body)
	{
		if (itemData.SlotIndex < 0 || itemData.SlotIndex >= body.slots.Length)
		{
			return;
		}

		if (MaterializeItem(itemData, body.transform.position) is not { } item)
		{
			return;
		}

		if (body.HoldingItem(itemData.SlotIndex))
		{
			// The slot already holds something (a restored container) — the
			// item goes inside it (SaveSystem semantics, Body.cs:1388 would
			// silently refuse the slot otherwise).
			body.GetItem(itemData.SlotIndex).GetComponent<Container>()?.LoadItem(item);
		}
		else
		{
			body.PickUpItem(item, itemData.SlotIndex, force: true);
		}
	}

	/// <summary>
	/// Materializes ONE item from its wire form at a point: instantiate by definition, stamp the instance id, apply
	/// the SavedItem fields, the liquid stacks, the component states and the container contents. Answers null when
	/// this client cannot create it at all (no prefab, or a prefab without an <c>Item</c>); the reason is logged.
	///
	/// <para>
	/// It PLACES nothing. A caller that has to ask a rule before deciding where the item goes (the placement's slot
	/// loop, the container's own capacity) does so with the object in hand and never has to build a second one —
	/// two objects with one instance id are how the handed-over toolbox was lost (batch <c>20261021-a</c>).
	/// </para>
	/// </summary>
	internal static Item? MaterializeItem(CharacterItemMsg itemData, Vector3 position)
	{
		var prefab = ItemPrefabResolver.Load(itemData.ItemId);
		if (prefab == null) // Unity object — ==
		{
			_log?.LogWarning("Restore: {ItemId} has no prefab — skipped.", itemData.ItemId);
			return null;
		}

		var go = Object.Instantiate(prefab, position, Quaternion.identity);
		go.SetActive(true);
		var item = go.GetComponent<Item>();
		if (item == null) // Unity object — ==
		{
			Object.Destroy(go);
			_log?.LogWarning("Restore: {ItemId} has no Item component — skipped.", itemData.ItemId);
			return null;
		}

		if (itemData.InstanceId != 0)
		{
			// Identity restore (exact rebuild): the reconnect-merge items carry
			// their transfer-table ids — an id-less restore instantiation reads
			// as a runtime spawn (reported with a NEW id the host never saw →
			// UnknownItem reject → rollback pulled the restored item back out;
			// the trashbag vanished and its contents landed on the ground).
			item.gameObject.AddComponent<ItemInstanceId>().Id = itemData.InstanceId;
		}

		RestoreTopLevel(item, itemData);
		RestoreContents(item, itemData.Contents);

		return item;
	}

	/// <summary>Restore this instance without changing its placement or materializing any children.</summary>
	internal static void RestoreTopLevel(Item item, CharacterItemMsg data)
	{
		item.condition = data.Condition; // SetCondition would drain liquid by ratio.
		item.favourited = data.Favourited;
		item.label = data.Label ?? "";
		item.colorSwatch = data.ColorSwatch;
		RestoreLiquids(item, data.Liquids);
		RestoreComponentStates(item, data.Components);
	}

	internal static void RestoreLiquids(Item item, List<LiquidStackMsg> liquids)
	{
		var water = item.GetComponent<WaterContainerItem>();
		if (water == null) // Unity object — ==
		{
			return;
		}

		// Rebuild the stack directly instead of AddLiquid-ing: the prefab's
		// Awake already filled the default contents (WaterContainerItem.Awake),
		// so an additive restore reads "full" again. The capture side reads the
		// same public field, so this round-trips exactly (including an empty
		// stack).
		water.stack = [.. liquids.Select(l => new LiquidStack(l.LiquidId, l.Amount))];
	}

	internal static void RestoreComponentStates(Item item, List<ComponentStateMsg> states)
	{
		if (states.Count == 0)
		{
			return;
		}
		var components = item.GetComponents<Component>();
		foreach (var state in states)
		{
			if (state.TypeName == nameof(StartingGift))
			{
				// Only a world landing has a viewer. Never reserve inventory or display copies.
				continue;
			}

			if (state.TypeName == nameof(ItemLock))
			{
				if (item.transform.parent == null && WorldGeneration.world != null
					&& LayerSupplies.CanStack(WorldGeneration.world.biomeDepth, item.id)
					&& item.GetComponent<ItemLock>() == null)
				{
					item.gameObject.AddComponent<ItemLock>();
				}
				continue;
			}

			if (state.TypeName == nameof(BoughtItem))
			{
				var remaining = state.Fields.Find(field => field.Name == nameof(BoughtItem.time) && field.Kind == SaveableFieldKind.Float);
				if (remaining is not null && remaining.FloatValue > 0f && remaining.FloatValue <= 300f)
				{
					if (!item.TryGetComponent<BoughtItem>(out var bought))
					{
						bought = item.gameObject.AddComponent<BoughtItem>();
					}
					bought.time = Mathf.Min(bought.time, remaining.FloatValue);
				}
				continue;
			}

			Component? comp = null;
			foreach (var candidate in components)
			{
				if (candidate != null && candidate.GetType().Name == state.TypeName) // Unity object — ==
				{
					comp = candidate;
					break;
				}
			}
			if (comp == null) // Unity object — ==
			{
				_log?.LogWarning("Restore: component {Type} not found on {Item} — its state is skipped.", state.TypeName, item.id);
				continue;
			}

			if (comp is NonDescriptCan && !CanContents.Validate(state.Fields, out var refusal))
			{
				_log?.LogWarning("Skipping inconsistent can contents for {Item}: {Reason}", item.id, refusal?.Text);
				continue;
			}

			var plan = ItemComponentFields.For(comp.GetType());
			foreach (var field in state.Fields)
			{
				// Start has already run for an existing proxy. Only Activate updates the open sprite.
				if (comp is PlushScript plush && field.Name == nameof(PlushScript.index))
				{
					// A pre-existing local copy may already have drawn a different toy.
					if (field.Kind == SaveableFieldKind.Int && field.IntValue >= 0 && field.IntValue != plush.index
						&& field.IntValue < plush.possibleSprites.Length && field.IntValue < plush.possibleSounds.Length)
					{
						plush.index = field.IntValue;
						StartPlush.Value(plush);
					}
					continue;
				}

				if (comp is FlareScript flare && field.Name == nameof(FlareScript.activated) && field.Kind == SaveableFieldKind.Bool)
				{
					if (field.BoolValue && !flare.activated)
					{
						flare.Activate();
					}
					else if (!field.BoolValue && flare.activated)
					{
						flare.activated = false;
						var prefab = ItemPrefabResolver.Load(item.id);
						if (prefab != null && prefab.TryGetComponent(out SpriteRenderer source) && item.TryGetComponent(out SpriteRenderer targetSprite))
						{
							targetSprite.sprite = source.sprite;
						}
					}
					continue;
				}

				if (comp is CustomItemBehaviour custom
					&& CustomItemDataState.IsLiquidCentrifugeCooldownField(item.id, field))
				{
					custom.data = CustomItemDataState.WithLiquidCentrifugeCooldown(
						item.id, custom.data, field.FloatValue);

					// The prefab's own Start initializes data[0] to 0 after a
					// fresh Instantiate. A marker reapplies the synced value on
					// the next frame (after Start) so the transfer/reconnect
					// cooldown survives the native lifecycle.
					var restore = item.GetComponent<LiquidCentrifugeCooldownRestore>();
					if (restore == null) // Unity object — ==
					{
						restore = item.gameObject.AddComponent<LiquidCentrifugeCooldownRestore>();
					}

					restore.Cooldown = field.FloatValue;
					continue;
				}

				if (comp is CustomItemBehaviour dynamicCustom
					&& CustomItemDataState.IsDynamiteFuseField(item.id, field))
				{
					// No Start-time reset for dynamite (only liquidcentrifuge
					// initializes data), so setting the array directly is enough
					// for the remote clone to show the lit fuse.
					dynamicCustom.data = CustomItemDataState.WithDynamiteFuse(
						item.id, dynamicCustom.data, field.BoolValue);
					continue;
				}

				plan.Restore(comp, field);
			}
			// A teammate can feed from this copy before Unity's first Start.
			// The restored IDs keep the native initializer from drawing again.
			if (comp is NonDescriptCan restored && item.gameObject.scene.IsValid())
			{
				CanContents.Start(restored);
			}
		}
	}

	internal static void RestoreContents(Item containerItem, List<CharacterItemMsg> contents)
	{
		if (contents.Count == 0)
		{
			return;
		}

		var container = containerItem.GetComponent<Container>();
		if (container == null) // Unity object — ==
		{
			return;
		}

		foreach (var childData in contents)
		{
			RestoreContentDropping(containerItem, container, childData);
		}
	}

	/// <summary>
	/// Materializes ONE content item into a container (the shared step of the
	/// bulk restore, the correction apply and the give ladder's placement):
	/// instantiate by definition, restore the state, attach the instance id (a
	/// correction-addressed item must be findable by id afterwards — "the
	/// corrected contents vanished on the next action") and load it with the
	/// game's own semantics.
	///
	/// <para>
	/// A refusal never destroys the item: it answers <see cref="RestoredContent.Refused"/> with the real object, and
	/// the caller decides where it goes — the give ladder places it in a slot, because destroying it is reported as
	/// the id's end at the end of the frame and a caller that then rebuilds the same id loses the item on both
	/// clients (batch <c>20261021-a</c>'s handed-over toolbox). The only object this method destroys is a prefab
	/// instance that carries no <c>Item</c> at all, and therefore no instance id to report.
	/// </para>
	/// </summary>
	internal static RestoredContent RestoreContent(Item containerItem, Container container, CharacterItemMsg childData)
	{
		if (MaterializeItem(childData, containerItem.transform.position) is not { } child)
		{
			return RestoredContent.NotCreated();
		}

		// The container's own rules decide, BEFORE the load: Container.LoadItem returns silently when CanHoldItem is
		// false (Container.cs: "if (this.CanHoldItem(item) && …"), so a blind load leaves a materialized item with
		// no parent — carried by nobody, named by no report, and swept away by the next character snapshot. The
		// refusal hands the object back instead of destroying it: destroying an id-carrying item is reported as that
		// id's end at the end of the frame, and a caller that rebuilds the same id afterwards loses the item on both
		// clients (batch `20261021-a`).
		if (!container.CanHoldItem(child))
		{
			_log?.LogWarning("Restore: {ItemId} (id {InstanceId}) does not fit {Container} — refused by the container's own rule, not loaded.",
				childData.ItemId, childData.InstanceId, container.name);
			return RestoredContent.Refused(child, "the container's own rules refused it");
		}

		container.LoadItem(child);
		if (child.transform.parent != container.transform) // Unity object — ==
		{
			// LoadItem can refuse AFTER CanHoldItem (its own stacking rule and the distance gate) and it does so
			// silently: a child that did not land is carried by nobody and named by no report. Same answer as the
			// capacity refusal above — hand the object back, never destroy it here.
			_log?.LogWarning("Restore: {ItemId} (id {InstanceId}) did not land in {Container} despite CanHoldItem — refused by the container's own load.",
				childData.ItemId, childData.InstanceId, container.name);
			return RestoredContent.Refused(child, "the container refused the load");
		}

		return RestoredContent.Landed(child);
	}

	/// <summary>
	/// The restore paths' policy for a content item the container refused (user ruling 2026-10-23): it FALLS TO THE
	/// GROUND. Destroying it reports the id dead and loses a legitimate item; a free slot is not a destination known
	/// to work either, because that slot may itself be a container with no room. The object the restore already
	/// materialized is therefore reported as a WORLD item where it was restored to, through the same creation report
	/// the give ladder's drop rung and the console's <c>/summon</c> use, so the host keeps the id as a world item
	/// instead of storing it terminal. The give ladder does not use this: it places the object it gets back (a slot,
	/// or the world when even that has no room).
	/// </summary>
	internal static void RestoreContentDropping(Item containerItem, Container container, CharacterItemMsg childData)
	{
		if (RestoreContent(containerItem, container, childData) is not { Loaded: false, Item: { } refused })
		{
			return;
		}

		if (_refusedContentDrop is { } drop)
		{
			drop(refused, "Restore");
			return;
		}

		// Unbound (a test host, or a composition that forgot to bind): the object stays where the restore put it and
		// is NOT destroyed — the ruling is that an item never vanishes because a container disagreed. The warning is
		// the observable that its creation was never reported.
		_log?.LogWarning(
			"Restore: {ItemId} (id {InstanceId}) was refused and is left in the world UNREPORTED — no refused-content drop is bound to this process.",
			childData.ItemId, childData.InstanceId);
	}
}
