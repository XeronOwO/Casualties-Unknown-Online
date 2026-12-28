using System;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

internal static class VesselActions
{
	internal static ModVesselActions For(string id) => id switch
	{
		"transparentsyringe" => ModVesselActions.Inject,
		"quantitativeinjector" => ModVesselActions.DrawBlood | ModVesselActions.Inject,
		"transparentspraybottle" => ModVesselActions.ApplyToLimb,
		"smallmedicinebottle" or "makeshiftwaterjug" => ModVesselActions.Drink,
		_ => ModVesselActions.None
	};

	internal static void Register(IModItemActions actions, string id)
	{
		var kind = For(id);
		if (((kind & (ModVesselActions.Drink | ModVesselActions.DrawBlood)) != 0 && !actions.TryRegisterUse(id, Use))
			|| ((kind & (ModVesselActions.Inject | ModVesselActions.ApplyToLimb)) != 0 && !actions.TryRegisterLimbUse(id, Treat)))
		{
			throw new InvalidOperationException($"Cannot register vessel actions for {id}.");
		}
	}

	private static void Use(IModItemActionContext action)
	{
		if (action.NativeObject == null || !action.NativeObject.TryGetComponent<WaterContainerItem>(out var vessel)
			|| action.Body.NativeObject == null || !action.Body.NativeObject.TryGetComponent<Body>(out var body))
		{
			return;
		}
		switch (action.ItemId)
		{
			case "quantitativeinjector":
				Item.DrawBlood(vessel, body.limbs[1], vessel.GetComponent<Item>());
				break;
			case "smallmedicinebottle":
				vessel.Drink(body, 10f, "pills");
				break;
			case "makeshiftwaterjug":
				vessel.Drink(body);
				break;
		}
	}

	private static void Treat(IModItemActionContext action)
	{
		var target = action.Limb?.NativeObject;
		if (action.NativeObject == null || !action.NativeObject.TryGetComponent<WaterContainerItem>(out var vessel)
			|| target == null || !target.TryGetComponent<Limb>(out var limb))
		{
			return;
		}

		// These calls also drive CUO's medical view. It intercepts each native
		// dose and lets the patient apply the accepted liquid on their timeline.
		switch (action.ItemId)
		{
			case "transparentsyringe":
				MinigameBase.main.StartMinigame(new SyringeMinigame(
					multiplier => vessel.Inject(limb, multiplier * 80f), limb, vessel.AverageColor()), vessel.GetComponent<Item>());
				break;
			case "quantitativeinjector":
				WoundView.view.AddImageToLimb(limb, Resources.Load<Sprite>("Special/injectionWound"), false);
				vessel.Inject(limb, 33.334f);
				Sound.Play("syringe", limb.body.transform.position);
				break;
			case "transparentspraybottle":
				Sound.Play("spray", limb.transform.position);
				vessel.ApplyToLimb(limb, 10f);
				break;
		}
	}
}
