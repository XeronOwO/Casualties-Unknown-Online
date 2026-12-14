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
	static string terrain, liquids, placement, random, atFade;
	static int bands, descriptions, stale;
	static float titleTime, descriptionDelay;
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
		var move = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(WorldGeneration), "WorldPlaceEntities"));
		hooks.Patch(move, postfix: new HarmonyMethod(typeof(AcceptanceLayerArrival).GetMethod("Placement")));
		Observe(Adapter("World.FluidSimulationAuthority"), "SimulateBand", "Band");
		Observe(typeof(WorldGeneration), "DistributeMiniBarrels", "AtFade");
		var poll = AccessTools.Method(Adapter("WorldGenPatchAdapter"), "PollModifierDraw");
		hooks.Patch(poll, postfix: new HarmonyMethod(typeof(AcceptanceLayerArrival).GetMethod("Poll").MakeGenericMethod(poll.ReturnType)));
		Observe(Adapter("WorldGenPatchAdapter"), "OnWorldGenerated", "Finish");
		Observe(typeof(PlayerCamera), "DoAlert", "Alert");
	}

	public static void Band()
	{
		if (armed && finishes == 0 && WorldGeneration.world.generatingWorld) bands++;
	}

	// A later host draw can make the final random streams match even when entity placement diverged.
	public static void Placement(bool __result)
	{
		if (armed && !__result) placement = RandomState();
	}

	static string RandomState()
	{
		return (string)AccessTools.Method(Adapter("WorldGen.WorldGenRandomIsolation"), "StateHex").Invoke(null, null);
	}

	public static void AtFade()
	{
		if (!armed) return;
		var hash = 14695981039346656037UL;
		foreach (var cell in FluidManager.main.fluid) hash = unchecked((hash ^ cell) * 1099511628211UL);
		atFade = hash.ToString("X16");
		holding = host;
	}

	public static void Poll<T>(ref T __result) where T : struct
	{
		// Delay only the host's Ready response. The guest polls its actual decision and the draw stays native.
		if (armed) polls++;
		if (holding && __result.ToString() == "Ready") __result = (T)Enum.Parse(typeof(T), "Waiting");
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
		random = RandomState();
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
		if (!armed || !__runOriginal || WorldGeneration.world == null) return;
		var world = WorldGeneration.world;
		if (!important) {
			if (!text.StartsWith("<color=\"orange\">", StringComparison.Ordinal)) return;
			foreach (var modifier in LayerModifier.availableModifiers) {
				if (text != "<color=\"orange\">" + Locale.GetOther("layermodifier" + modifier.modifierIndex + "dsc") + "</color>") continue;
				if (!modifier.active || titles != 1) stale++;
				else { descriptions++; descriptionDelay = Time.realtimeSinceStartup - titleTime; }
				break;
			}
			return;
		}
		var prefix = Locale.GetOther("layer") + " " + (world.biomeDepth + 1) + "\n";
		if (!text.StartsWith(prefix, StringComparison.Ordinal)) return;
		titles++;
		titleTime = Time.realtimeSinceStartup;
		foreach (var modifier in LayerModifier.availableModifiers) {
			if (modifier.active) prefix += "<color=\"orange\">" + Locale.GetOther("layermodifier" + modifier.modifierIndex) + "</color> ";
		}
		correctTitle = text == prefix + world.biomeTitles[world.biomeDepth] && __instance.alertText.text == text;
	}

	public static string Run(string mode)
	{
		if (mode == "stop") {
			armed = false;
			holding = false;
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
			bands = stale = descriptions = 0;
			titleTime = descriptionDelay = 0f;
			random = placement = terrain = liquids = atFade = "";
			armed = true;
		} else if (mode == "clear") {
			if (!holding || !empty || !host || !WorldGeneration.world.generatingWorld) return "{\"ok\":false,\"error\":\"outside-empty-fixture\"}";
			removed += Unclaimed(true);
		} else if (mode == "release") {
			if (!holding) return "{\"ok\":false,\"error\":\"not-held\"}";
			holding = false;
		}
		return "{\"ok\":true,\"holding\":" + (holding ? "true" : "false") + ",\"polls\":" + polls + ",\"finishes\":" + finishes
			+ ",\"titles\":" + titles + ",\"correctTitle\":" + (correctTitle ? "true" : "false") + ",\"light\":" + (light ? "true" : "false")
			+ ",\"correctLight\":" + (correctLight ? "true" : "false") + ",\"depth\":" + depth + ",\"chance\":" + chance
			+ ",\"active\":" + active + ",\"index\":" + index + ",\"flooded\":" + flooded + ",\"placed\":" + placed + ",\"removed\":" + removed
			+ ",\"bands\":" + bands + ",\"atFade\":\"" + atFade + "\",\"placement\":\"" + placement + "\""
			+ ",\"descriptions\":" + descriptions + ",\"stale\":" + stale + ",\"delayMs\":" + Mathf.RoundToInt(descriptionDelay * 1000f)
			+ ",\"pending\":" + (holding && empty ? Unclaimed(false) : -1) + ",\"terrain\":\"" + terrain + "\",\"liquids\":\"" + liquids + "\",\"random\":\"" + random + "\"}";
	}
}
