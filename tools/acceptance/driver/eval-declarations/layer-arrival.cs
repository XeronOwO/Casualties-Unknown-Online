// eval declaration: layer-arrival
// declares: AcceptanceLayerArrival
// serves: layer-arrival
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CasualtiesUnknownOnline.GameAdapter.Items;

public static class AcceptanceLayerArrival
{
	static Harmony hooks;
	static bool holding, host, empty, armed, correctLight, correctTitle, light;
	static int polls, finishes, titles, placed, removed, active, index, flooded, depth, chance;
	static string terrain, liquids, random, atFade;
	static int bands;
	static object originalChance;
	static Func<Item, bool> ground, display;

	static Type Adapter(string name)
	{
		return Type.GetType("CasualtiesUnknownOnline.GameAdapter." + name + ", CasualtiesUnknownOnline.GameAdapter", true);
	}

	static void Observe(Type owner, string name, string handler)
	{
		hooks.Patch(AccessTools.Method(owner, name), postfix: new HarmonyMethod(typeof(AcceptanceLayerArrival).GetMethod(handler)));
	}

	static void Start()
	{
		if (hooks != null) return;
		var sync = Adapter("Items.ItemWorldSync");
		ground = (Func<Item, bool>)AccessTools.Method(sync, "IsStandaloneWorldItem").CreateDelegate(typeof(Func<Item, bool>));
		display = (Func<Item, bool>)AccessTools.Method(sync, "IsDisplayProxy").CreateDelegate(typeof(Func<Item, bool>));
		hooks = new Harmony("cuo.acceptance.layer-arrival");
		Observe(typeof(GlobalDark), "Update", "Hold");
		Observe(Adapter("World.FluidSimulationAuthority"), "SimulateBand", "Band");
		Observe(typeof(WorldGeneration), "DistributeMiniBarrels", "AtFade");
		Observe(Adapter("WorldGenPatchAdapter"), "PollModifierDraw", "Poll");
		Observe(Adapter("WorldGenPatchAdapter"), "OnWorldGenerated", "Finish");
		Observe(typeof(PlayerCamera), "DoAlert", "Alert");
	}

	public static void Band()
	{
		if (armed && finishes == 0 && WorldGeneration.world.generatingWorld) bands++;
	}

	public static void Hold()
	{
		// Another scene callback may release stayDark. Keep the native wait pending until the guest polls.
		if (holding) GlobalDark.main.Darken();
	}

	public static void AtFade()
	{
		if (!armed) return;
		var hash = 14695981039346656037UL;
		foreach (var cell in FluidManager.main.fluid) hash = unchecked((hash ^ cell) * 1099511628211UL);
		atFade = hash.ToString("X16");
		if (!host) return;
		holding = true;
		GlobalDark.main.SetStayDark(true);
	}

	public static void Poll()
	{
		if (armed) polls++;
	}

	static int Unclaimed(bool clear)
	{
		var count = 0;
		foreach (var item in new List<Item>(Item.allItems)) {
			if (item == null || item.GetComponent<ItemInstanceId>() != null || !ground(item) || display(item)) continue;
			count++;
			if (clear) UnityEngine.Object.Destroy(item.gameObject);
		}
		return count;
	}

	public static void Finish()
	{
		if (!armed) return;
		finishes++;
		var world = WorldGeneration.world;
		depth = world.biomeDepth;
		chance = (int)WorldGeneration.GetRunSettingFloat("layermodifierchance");
		random = (string)AccessTools.Method(Adapter("WorldGen.WorldGenRandomIsolation"), "StateHex").Invoke(null, null);
		placed = Unclaimed(false);
		light = ((Behaviour)WWMRLight.inst.light).enabled;
		correctLight = light == (depth == 9 || world.specialLightEnable);
		foreach (var modifier in LayerModifier.availableModifiers) {
			if (modifier.active) { active++; index = modifier.modifierIndex; }
		}
		var blocks = (ushort[,])AccessTools.Field(typeof(WorldGeneration), "worldBlocks").GetValue(world);
		var fluid = FluidManager.main.fluid;
		var ceiling = world.WorldToBlockPos(PlayerCamera.main.body.transform.position).y;
		var a = 14695981039346656037UL;
		var b = a;
		for (var y = 0; y < blocks.GetLength(1); y++) {
			for (var x = 0; x < blocks.GetLength(0); x++) {
				a = unchecked((a ^ blocks[x, y]) * 1099511628211UL);
				b = unchecked((b ^ fluid[x, y]) * 1099511628211UL);
				if (y >= ceiling && fluid[x, y] != 0) flooded++;
			}
		}
		terrain = a.ToString("X16");
		liquids = b.ToString("X16");
	}

	public static void Alert(PlayerCamera __instance, string text, bool important, bool __runOriginal)
	{
		if (!armed || !__runOriginal || !important || WorldGeneration.world == null) return;
		var world = WorldGeneration.world;
		var prefix = Locale.GetOther("layer") + " " + (world.biomeDepth + 1) + "\n";
		if (!text.StartsWith(prefix, StringComparison.Ordinal)) return;
		titles++;
		foreach (var modifier in LayerModifier.availableModifiers) {
			if (modifier.active) prefix += "<color=\"orange\">" + Locale.GetOther("layermodifier" + modifier.modifierIndex) + "</color> ";
		}
		correctTitle = text == prefix + world.biomeTitles[world.biomeDepth] && __instance.alertText.text == text;
	}

	static void Release()
	{
		if (holding && GlobalDark.main != null) GlobalDark.main.SetStayDark(false);
		holding = false;
	}

	public static string Run(string mode)
	{
		if (mode == "stop") {
			armed = false;
			Release();
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			if (originalChance != null && WorldGeneration.runSettings != null) WorldGeneration.runSettings["layermodifierchance"] = originalChance;
			originalChance = null;
		} else if (mode == "host-hit" || mode == "host-empty" || mode == "guest") {
			Start();
			host = mode != "guest";
			empty = mode == "host-empty";
			if (originalChance == null) originalChance = WorldGeneration.runSettings["layermodifierchance"];
			if (host) {
				WorldGeneration.runSettings = new Dictionary<string, object>(WorldGeneration.runSettings);
				WorldGeneration.runSettings["layermodifierchance"] = empty ? 0f : 100f;
			}
			polls = finishes = titles = active = flooded = removed = placed = 0;
			depth = chance = index = -1;
			light = correctLight = correctTitle = false;
			bands = 0;
			random = terrain = liquids = atFade = "";
			armed = true;
		} else if (mode == "clear") {
			if (!holding || !empty || !host || !WorldGeneration.world.generatingWorld) return "{\"ok\":false,\"error\":\"outside-empty-fixture\"}";
			removed += Unclaimed(true);
		} else if (mode == "release") {
			if (!holding) return "{\"ok\":false,\"error\":\"not-held\"}";
			Release();
		}
		return "{\"ok\":true,\"holding\":" + (holding ? "true" : "false") + ",\"polls\":" + polls + ",\"finishes\":" + finishes
			+ ",\"titles\":" + titles + ",\"correctTitle\":" + (correctTitle ? "true" : "false") + ",\"light\":" + (light ? "true" : "false")
			+ ",\"correctLight\":" + (correctLight ? "true" : "false") + ",\"depth\":" + depth + ",\"chance\":" + chance
			+ ",\"active\":" + active + ",\"index\":" + index + ",\"flooded\":" + flooded + ",\"placed\":" + placed + ",\"removed\":" + removed
			+ ",\"bands\":" + bands + ",\"atFade\":\"" + atFade + "\""
			+ ",\"pending\":" + (holding && empty ? Unclaimed(false) : -1) + ",\"terrain\":\"" + terrain + "\",\"liquids\":\"" + liquids + "\",\"random\":\"" + random + "\"}";
	}
}
