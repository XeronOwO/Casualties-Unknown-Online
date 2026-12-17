// eval declaration: layer-arrival
// declares: AcceptanceLayerArrival
// serves: layer-arrival
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;

public static class AcceptanceLayerArrival
{
	static Harmony hooks;
	static bool holding, host, empty, armed, correctLight, correctTitle, light;
	static bool slowGuest, landed, resurrected;
	static bool earlyTag, hitPublished;
	static ulong retired;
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
		hooks.Patch(AccessTools.Method(Adapter("WorldGen.GeneratedItemAuthority"), "Publish"),
			prefix: new HarmonyMethod(typeof(AcceptanceLayerArrival).GetMethod("EarlyHit")),
			postfix: new HarmonyMethod(typeof(AcceptanceLayerArrival).GetMethod("Published")));
		Observe(Adapter("WorldGen.GeneratedItemApplication"), "OnWorldItemsSnapshot", "Census");
		Observe(Adapter("WorldGen.GeneratedItemReconcile"), "Apply", "Landing");
		Observe(typeof(PlayerCamera), "DoAlert", "Alert");
	}

	// A trap can hit an already placed item before its first ground census.
	public static void EarlyHit(out Item __state)
	{
		__state = null;
		if (!armed || !host || empty || finishes != 1) return;
		foreach (var item in Item.allItems) {
			if (item == null || item.condition <= 0f || item.GetComponent<ItemInstanceId>() != null || !ground(item) || display(item)) continue;
			__state = item;
			item.SetCondition(item.condition * 0.75f);
			var port = AccessTools.Property(Adapter("PatchBridge"), "WorldItemSimulation").GetValue(null, null);
			AccessTools.Method(port.GetType(), "ReportWorldItemHit").Invoke(port, new object[] { item });
			earlyTag = item.GetComponent<ItemInstanceId>() != null;
			break;
		}
	}

	public static void Published(Item __state)
	{
		if (__state == null) return;
		var tag = __state.GetComponent<ItemInstanceId>();
		if (tag == null || tag.Id == 0) return;
		var row = Kernel().FindItem(tag.Id);
		hitPublished = row.HasValue && row.Value.Location.Kind == ItemLocationKind.World
			&& row.Value.Identity.DefinitionId == __state.id && row.Value.Data.Condition == __state.condition;
	}

	public static void Census(IReadOnlyList<WorldItem> __0)
	{
		if (!armed || !slowGuest || !holding || retired != 0) return;
		var parents = new HashSet<ulong>();
		foreach (var row in Kernel().QueryItems().Values) {
			if (row.Location.Kind == ItemLocationKind.Contained) parents.Add(row.Location.ParentItemId);
		}
		foreach (var entry in __0) {
			if (entry.ParentItemId == 0 && !parents.Contains(entry.ItemId)) {
				retired = entry.ItemId;
				return;
			}
		}
	}

	static ItemKernelAuthority Kernel()
	{
		return (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
	}

	public static void Landing()
	{
		if (!armed || !slowGuest || retired == 0 || landed) return;
		landed = true;
		Item item;
		resurrected = ItemInstanceId.TryFindItem(retired, out item) && item != null && ground(item) && !display(item);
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
		holding = host || slowGuest;
	}

	public static void Poll<T>(ref T __result) where T : struct
	{
		// Delay the selected client's Ready response. Both decisions and the draw stay native.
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
		} else if (mode == "host-hit" || mode == "host-empty" || mode == "guest" || mode == "slow-guest") {
			Start();
			slowGuest = mode == "slow-guest";
			host = mode == "host-hit" || mode == "host-empty";
			retired = 0;
			earlyTag = hitPublished = false;
			landed = resurrected = false;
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
		} else if (mode.StartsWith("retire-")) {
			Item item;
			if (!host || !armed || empty || finishes == 0 || WorldGeneration.world.generatingWorld
				|| !ulong.TryParse(mode.Substring(7), out retired) || retired == 0
				|| !ItemInstanceId.TryFindItem(retired, out item) || item == null || !ground(item) || display(item))
				return "{\"ok\":false,\"error\":\"not-published-ground\"}";
			UnityEngine.Object.Destroy(item.gameObject);
		} else if (mode == "clear") {
			if (!holding || !empty || !host || !WorldGeneration.world.generatingWorld) return "{\"ok\":false,\"error\":\"outside-empty-fixture\"}";
			removed += Unclaimed(true);
		} else if (mode == "release") {
			if (!holding) return "{\"ok\":false,\"error\":\"not-held\"}";
			holding = false;
		}
		var terminal = retired != 0 && Kernel().FindItem(retired)?.Location.Kind == ItemLocationKind.Terminal;
		return "{\"ok\":true,\"holding\":" + (holding ? "true" : "false") + ",\"polls\":" + polls + ",\"finishes\":" + finishes
			+ ",\"earlyTag\":" + (earlyTag ? "true" : "false") + ",\"hitPublished\":" + (hitPublished ? "true" : "false")
			+ ",\"retired\":\"" + retired + "\",\"terminal\":" + (terminal ? "true" : "false") + ",\"landed\":" + (landed ? "true" : "false") + ",\"resurrected\":" + (resurrected ? "true" : "false")
			+ ",\"titles\":" + titles + ",\"correctTitle\":" + (correctTitle ? "true" : "false") + ",\"light\":" + (light ? "true" : "false")
			+ ",\"correctLight\":" + (correctLight ? "true" : "false") + ",\"depth\":" + depth + ",\"chance\":" + chance
			+ ",\"active\":" + active + ",\"index\":" + index + ",\"flooded\":" + flooded + ",\"placed\":" + placed + ",\"removed\":" + removed
			+ ",\"bands\":" + bands + ",\"atFade\":\"" + atFade + "\",\"placement\":\"" + placement + "\""
			+ ",\"descriptions\":" + descriptions + ",\"stale\":" + stale + ",\"delayMs\":" + Mathf.RoundToInt(descriptionDelay * 1000f)
			+ ",\"pending\":" + (holding && empty ? Unclaimed(false) : -1) + ",\"terrain\":\"" + terrain + "\",\"liquids\":\"" + liquids + "\",\"random\":\"" + random + "\"}";
	}
}
