using System;
using System.Text;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;

namespace CasualtiesCraft;

internal static class SurgeryActions
{
	internal const string Kit = "brainsurgerykit";
	internal const string Table = "asepticoperatingtable";
	internal const string Pump = "extracorporealcirculationdevice";
	internal const string Feeder = "nutrientsupplydevice";
	internal const string Jammer = "chipjammer";

	internal static void Register(IModItemActions actions)
	{
		if (!actions.TryRegisterUse("brainsurgerychecklist", Inspect)
			|| !actions.TryRegisterUse(Kit, Inspect)
			|| !actions.TryRegisterUse("brain_chip", Inspect))
		{
			throw new InvalidOperationException("Cannot register the surgical equipment.");
		}
	}

	internal static SurgeryReadiness Assess(CasualtiesCraftMod mod, Body body, Item? kit, float? table)
	{
		float? Charge(string id)
		{
			var worn = body.GetWearable(id);
			return worn == null ? null : worn.battery == null ? 0 : worn.battery.GetCharge();
		}

		return new SurgeryReadiness(body.skills.INT, kit == null ? null : kit.condition, table,
			Charge(Pump), body.bloodScale > 0 ? mod.Blood.Volume / (5000 * body.bloodScale) : 0, Charge(Feeder), Charge(Jammer));
	}

	private static void Inspect(IModItemActionContext action)
	{
		if (GameBindings.Active is not { Game: { } game } mod || !ToolActions.Local(action, out var body, out var item))
		{
			return;
		}
		if (item.id != "brainsurgerychecklist")
		{
			PlayerCamera.main.DoAlert(item.id == Kit ? mod.Translate("building", "asepticoperatingtable_building_use")
				: mod.Translate("item", "brain_chipdsc"), false);
			return;
		}
		if (!body.canRead || ScrollableText.textExists)
		{
			return;
		}
		if (body.skills.INT < 21)
		{
			ScrollableText.CreateText(mod.Translate("other", "brainsurgery_check_fail"));
			return;
		}

		body.FindByIdThorough(Kit, out var kit);
		var table = game.NearestTable(body.transform.position, 6f)?.Condition;
		if (!table.HasValue && body.FindByIdThorough(Table, out var spare))
		{
			table = spare.condition;
		}
		var status = Assess(mod, body, kit, table);
		var text = new StringBuilder(mod.Translate("other", "brainsurgery_check"));
		Line(Kit, status.Kit, "notheld");
		Line(Table, status.Table, "notinstalled");
		Line(Pump, status.Pump);
		text.AppendLine().Append(Check("blueblood")).Append(' ').Append(Check("blueblood_percent", Percent(status.Blood)));
		Line(Feeder, status.Feeder);
		Line(Jammer, status.Jammer);
		text.AppendLine().AppendLine().Append(Check("success_rate")).Append(' ').Append(Percent(status.Chance));
		ScrollableText.CreateText(text.ToString());
		mod.Journal.ReadChecklist(item.GetComponent<IModItemIdentity>()?.Id ?? 0, body.skills.INT);

		string Check(string key, params object[] args) => mod.Translate("other", "brainsurgery_check_" + key, args);

		void Line(string id, float? condition, string absent = "notequipped")
		{
			text.AppendLine().Append(mod.Translate("item", id)).Append(' ');
			text.Append(condition.HasValue ? Check("state", Percent(condition.Value))
				: PlayerCamera.ConditionToColorCode(0) + Check(absent) + PlayerCamera.EndColor());
		}
	}

	private static string Percent(float value)
	{
		var amount = Mathf.Clamp01(value);
		var percent = amount is > 0 and < 0.01f ? "<1" : Mathf.FloorToInt(amount * 100).ToString();
		return PlayerCamera.ConditionToColorCode(amount) + percent + "%" + PlayerCamera.EndColor();
	}
}
