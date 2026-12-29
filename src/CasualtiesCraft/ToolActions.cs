using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesCraft;

internal static class ToolActions
{
	private const ushort WoodBoard = 11;
	private static readonly string[] Swings = ["BSSwing1", "BSSwing2", "BSSwing3", "BSSwing4"];

	internal static void Register(IModItemActions actions)
	{
		var salvage = SalvageSpec.Load();
		if (!actions.TryRegisterUse("wirecutter", action => Cut(action, salvage))
			|| !actions.TryRegisterUse("electricmachete", Swing)
			|| !actions.TryRegisterLimbUse("electricmachete", Treat)
			|| !actions.TryRegisterUse("woodbuildingpack", Place)
			|| !actions.TryRegisterUse(SurgeryActions.Table, Place)
			|| !actions.TryRegisterUse("plasticexplosivepack", Place))
		{
			throw new InvalidOperationException("Cannot register CasualtiesCraft tool actions.");
		}
	}

	internal static float AfterUse(float condition, int uses)
	{
		var remaining = condition - 1f / uses;
		return remaining < 0.000001f ? 0f : remaining;
	}

	internal static bool Local(IModItemActionContext action, out Body body, out Item item)
	{
		body = null!;
		item = null!;
		return action.Body.NativeObject != null && action.Body.NativeObject.TryGetComponent(out body)
			&& PlayerCamera.main != null && PlayerCamera.main.body == body
			&& action.NativeObject != null && action.NativeObject.TryGetComponent(out item);
	}

	private static void Cut(IModItemActionContext action, IReadOnlyDictionary<ContentId, SalvageSpec> recipes)
	{
		var mod = GameBindings.Active;
		if (mod == null || !Local(action, out var body, out var cutter) || cutter.condition <= 0f)
		{
			return;
		}
		var held = body.GetItem(body.handSlot);
		if (held == null || held == cutter)
		{
			PlayerCamera.main.DoAlert(mod.Translate("other", "wirecutter_empty"), false);
			return;
		}
		if (!SalvageSpec.CanCut(body.skills.INT, body.HoldingItem(held), held.favourited))
		{
			var reason = body.skills.INT < 10 ? "wirecutter_skill" : held.favourited ? "wirecutter_protected" : "wirecutter_empty";
			PlayerCamera.main.DoAlert(mod.Translate("other", reason), false);
			return;
		}

		var owner = mod.Context.ContentOwners.TryGetOwner(ModContentKind.Item, held.id, out var name)
			? name : ContentId.BuiltInNamespace;
		if (!ContentId.TryCreate(owner, held.id, out var address) || !recipes.TryGetValue(address, out var recipe))
		{
			PlayerCamera.main.DoAlert(mod.Translate("other", "wirecutter_norecipe", held.fullName), false);
			return;
		}

		// Reject before removing anything if the game has not finished building its item table.
		foreach (var part in recipe.Parts)
		{
			if (!Item.GlobalItems.ContainsKey(ContentId.Parse(part.Id).Path))
			{
				return;
			}
		}
		if (held.battery != null)
		{
			held.battery.UnloadBattery();
		}
		if (held.container != null)
		{
			held.container.UnloadAllItems();
		}
		if (held.TryGetComponent<WaterContainerItem>(out var liquid) && liquid.stack.Count > 0)
		{
			var bottle = Utils.Create("craftingbottle", body.transform.position, 0f);
			var vessel = bottle.GetComponent<WaterContainerItem>();
			vessel.stack.AddRange(liquid.stack);
			liquid.stack.Clear();
			vessel.UpdateCondition();
			body.AutoPickUpItem(bottle.GetComponent<Item>());
			Object.Destroy(bottle, 300f);
		}
		body.DropItem(held);
		Object.Destroy(held.gameObject);
		cutter.condition = AfterUse(cutter.condition, 20);
		foreach (var part in recipe.Parts)
		{
			var id = ContentId.Parse(part.Id).Path;
			for (var i = 0; i < part.Count; i++)
			{
				var material = Utils.Create(id, body.transform.position, 0f).GetComponent<Item>();
				material.condition = part.Condition;
				if (material.battery != null)
				{
					material.battery.UnloadBattery(skipSpawn: true);
				}
				body.AutoPickUpItem(material);
			}
		}
		Sound.Play("combine", body.transform.position);
	}

	private static void Swing(IModItemActionContext action)
	{
		if (!Local(action, out var body, out var blade))
		{
			return;
		}
		var powered = Powered(blade);
		var swing = new AttackInfo
		{
			damage = powered ? 300f : 100f,
			structuralDamage = 66f,
			attackCooldownMult = 0.44f,
			distance = 5.75f,
			knockBack = 300f,
			cooldown = 0.32f,
			attackAnim = Resources.Load<GameObject>("SwingAnim"),
			staminaUse = 0.7f,
			swingSounds = Swings,
			volume = 0.5f,
			rotateAmount = 15.5f
		};
		action.Attack(() => body.Attack(swing, 0), () =>
		{
			if (powered && blade != null && blade.battery != null)
			{
				Drain(blade);
			}
		});
	}

	private static bool Powered(Item blade) => blade.battery != null && blade.battery.hasBattery
		&& blade.battery.maxCharge > 0f && blade.condition > 0f;

	private static void Drain(Item blade)
	{
		blade.battery.DrainCharge(0.01f);
		blade.condition = Mathf.Max(0f, blade.condition);
	}

	private static void Treat(IModItemActionContext action)
	{
		var target = action.Limb?.NativeObject;
		if (target == null || !target.TryGetComponent<Limb>(out var limb)
			|| action.NativeObject == null || !action.NativeObject.TryGetComponent<Item>(out var blade))
		{
			return;
		}
		if (Powered(blade) && limb.bleedAmount > 0f)
		{
			Drain(blade);
			limb.skinHealth -= 12f;
			action.Limb!.SetVital(ModLimbVital.Bleed, limb.bleedAmount * 0.2f);
			limb.pain += 45f;
			Sound.Play("laser", limb.transform.position);
			return;
		}
		Item.DoAmputate(blade, limb);
	}

	private static void Place(IModItemActionContext action)
	{
		if (!Local(action, out var body, out var pack) || !body.canPlaceBlock
			|| pack.condition <= 0f && pack.id != SurgeryActions.Table)
		{
			return;
		}
		var world = WorldGeneration.world;
		Vector2 position = body.transform.position + (body.targetLookPos - body.transform.position).normalized * 5f;
		var hit = Physics2D.Linecast(body.transform.position, position, LayerMask.GetMask("Ground"));
		if (hit)
		{
			position = hit.point + hit.normal * 0.2f;
		}
		var cell = world.WorldToBlockPos(position);
		if (world.GetBlock(cell) != 0)
		{
			return;
		}
		if (pack.id == SurgeryActions.Table)
		{
			var center = new Vector2((int)position.x, (int)position.y + 1.1f);
			if (world.GetBlock(world.WorldToBlockPos(center)) == 0)
			{
				GameBindings.Active?.Tables.Place(pack, center, body.isRight);
			}
			return;
		}
		var charge = pack.id == "plasticexplosivepack";
		if (charge)
		{
			if (GameBindings.Active?.Context.EntitySpawn.TrySpawn("plasticexplosive", position.x, position.y, 0f) != true)
			{
				return;
			}
		}
		else
		{
			world.SetBlock(cell, WoodBoard);
			if (world.GetBlock(cell) != WoodBoard)
			{
				return;
			}
		}
		pack.condition = AfterUse(pack.condition, 10);
		if (pack.condition == 0f)
		{
			body.attackCooldown = 0.5f;
		}
		body.armsAnimator.Play("ArmsSwing", -1, 0f);
		Sound.Play(charge ? "rubber" : "wood", position);
	}
}
