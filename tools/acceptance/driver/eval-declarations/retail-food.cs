// eval declaration: retail-food
// declares: AcceptanceRetailFood
// serves: retail-food
using System;
using System.Text.Json;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;
using UnityEngine;

public static class AcceptanceRetailFood
{
	static Harmony hooks;
	static float hot, cold;
	static int heated, cooled, meals;
	public static void Timed(string id, float duration) {
		if (id == "hotsauce") { hot += duration; heated++; }
		if (id == "icecream") { cold += duration; cooled++; }
	}
	public static void Eat(Body __instance, float hungerAmount, float weightGain, int foodType) {
		if (__instance == PlayerCamera.main.body && hungerAmount == 8.5f && weightGain == 1f && foodType == 1) meals++;
	}
	public static string Run(string mode, string id) {
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			return "{\"ok\":true}";
		}
		var body = PlayerCamera.main.body;
		if (mode == "arm") {
			hot = cold = 0f;
			heated = cooled = meals = 0;
			hooks = new Harmony("cuo.acceptance.retail-food");
			hooks.Patch(AccessTools.Method(typeof(CoUtils), "DoTimedOp"), prefix: new HarmonyMethod(typeof(AcceptanceRetailFood).GetMethod("Timed")));
			hooks.Patch(AccessTools.Method(typeof(Body), "Eat", new Type[] { typeof(float), typeof(float), typeof(int) }), prefix: new HarmonyMethod(typeof(AcceptanceRetailFood).GetMethod("Eat")));
			return "{\"ok\":true}";
		}
		if (mode == "mix" || mode == "meat" || mode == "fruit" || mode == "can") {
			var slot = body.handSlot;
			if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"occupied\"}";
			var kind = mode == "mix" ? "waterbottle" : mode == "meat" ? "cookedanimalflesh" : mode == "can" ? "nondescriptcan" : "stonefruitclosed";
			var item = Utils.Create(kind, body.transform.position, 0f).GetComponent<Item>();
			item.condition = 1f;
			if (mode == "mix") {
				var c = item.GetComponent<WaterContainerItem>();
				c.DrainAll();
				c.AddLiquid("hotsauce", 30f);
				c.AddLiquid("icecream", 120f);
			}
			if (mode == "can") {
				var can = item.GetComponent<NonDescriptCan>();
				can.liquidIds = new System.Collections.Generic.List<string> { "hotsauce", "icecream", "hotsauce" };
				can.liquidWeights = new System.Collections.Generic.List<float> { 25.25f, 70f, 138.125f };
				can.foodValue = can.waterValue = can.fatValue = can.happinessValue = can.sicknessValue = 0f;
			}
			body.PickUpItem(item, slot, true);
			var tag = item.GetComponent<ItemInstanceId>();
			return JsonSerializer.Serialize(new { ok = tag != null && body.HoldingItem(item), id = tag == null ? "0" : tag.Id.ToString(), slot,
				x = Screen.width / 2, y = Screen.height / 2 });
		}
		var kernel = (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
		var row = kernel.FindItem(ulong.Parse(id));
		var a = 0f;
		var b = 0f;
		if (row.HasValue) foreach (var part in row.Value.Data.Liquids) {
			if (part.LiquidId == "hotsauce") a += part.Amount;
			if (part.LiquidId == "icecream") b += part.Amount;
		}
		Item scene;
		var held = ItemInstanceId.TryFindItem(ulong.Parse(id), out scene) && body.HoldingItem(scene);
		var contents = held ? scene.GetComponent<WaterContainerItem>() : null;
		return JsonSerializer.Serialize(new { ok = true, hot, cold, heated, cooled, meals, held, a, b,
			type = row.HasValue ? row.Value.Identity.DefinitionId : "", localType = held ? scene.id : "", slot = held ? body.SlotOf(scene) : -1,
			fill = row.HasValue ? row.Value.Data.Condition : -1f, stamina = body.stamina, disfigured = body.disfigured,
			live = contents == null ? -1f : contents.CurrentTotal, owner = row.HasValue ? row.Value.Location.Owner.Value.ToString() : "",
			kind = row.HasValue ? row.Value.Location.Kind.ToString() : "missing" });
	}
}
