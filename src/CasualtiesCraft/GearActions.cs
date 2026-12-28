using System;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

internal static class GearActions
{
	internal static void Register(IModItemActions actions)
	{
		if (!actions.TryRegisterUse("fueldispenser", Refuel) || !actions.TryRegisterUse("cleantowel", Wash))
		{
			throw new InvalidOperationException("Cannot register CasualtiesCraft equipment actions.");
		}
	}

	private static void Refuel(IModItemActionContext action)
	{
		if (action.NativeObject == null || !action.NativeObject.TryGetComponent<WaterContainerItem>(out var tank)
			|| action.Body.NativeObject == null || !action.Body.NativeObject.TryGetComponent<Body>(out var body)
			|| PlayerCamera.main == null || body != PlayerCamera.main.body)
		{
			return;
		}

		var available = tank.AmountOf("fuel");
		var remaining = available;
		Fill(body.GetWearable("jetpack"));
		Fill(body.GetWearable("rechargebelt"));
		var held = body.GetItem(body.handSlot);
		if (held != null && held.id is "lighter" or "portablegrill")
		{
			Fill(held);
		}
		if (remaining < available)
		{
			tank.Drain(tank.CalculateDrainSingleLiquid("fuel", available - remaining));
			Sound.Play("waterpour", body.transform.position);
		}

		void Fill(Item target)
		{
			if (target == null)
			{
				return;
			}
			var amount = EquipmentRules.Refill(remaining, target.condition);
			if (amount > 0f)
			{
				target.SetCondition(Mathf.Min(1f, target.condition + amount / EquipmentRules.TankMl));
				remaining -= amount;
			}
		}
	}

	private static void Wash(IModItemActionContext action)
	{
		if (action.NativeObject == null || !action.NativeObject.TryGetComponent<Item>(out var item) || item.condition <= 0f
			|| action.Body.NativeObject == null || !action.Body.NativeObject.TryGetComponent<Body>(out var body))
		{
			return;
		}
		item.condition = Mathf.Max(0f, item.condition - 0.05f);
		body.wetness += 20f;
		body.dirtyness = Mathf.Clamp(body.dirtyness - 33f, 0f, 100f);
		foreach (var limb in body.limbs)
		{
			limb.SetDisinfect(50f);
		}
		Sound.Play("splint", item.transform.position);
	}
}
