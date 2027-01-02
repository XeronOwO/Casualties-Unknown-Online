using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>
/// Opt-in capture between the last native generation step and the first application
/// of the host's item census. Read initial placement coordinates before physics,
/// but take the contents after native Start has had a chance to fill containers.
/// </summary>
internal static class SeedReplayRecorder
{
	private static readonly Dictionary<Item, string> Items = [];
	private static readonly Dictionary<BuildingEntity, string> Buildings = [];
	private static bool _armed;
	private static bool _recording;
	private static string[] _rows = [];

	// Unity may already have cached Awake and Start by the time a later
	// case requests a recording. Install once, then only collect while armed.
	internal static void Install(Harmony harmony)
	{
		var adapter = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.WorldGenPatchAdapter");
		var generation = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.World.WorldParamsService");
		harmony.Patch(AccessTools.Method(generation, "ResetGenStreamToBaseline"), prefix: Hook(nameof(Begin)));
		harmony.Patch(AccessTools.Method(typeof(Item), "Awake"), postfix: Hook(nameof(ItemPlaced)));
		harmony.Patch(AccessTools.Method(typeof(BuildingEntity), "Start"), prefix: Hook(nameof(BuildingPlaced)));
		harmony.Patch(AccessTools.Method(adapter, "OnWorldGenerated"), prefix: Hook(nameof(End)));
	}

	internal static void Arm()
	{
		_armed = true;
		_rows = [];
	}

	internal static void Stop()
	{
		_armed = false;
		_recording = false;
		Items.Clear();
		Buildings.Clear();
		_rows = [];
	}

	internal static string[] Read() => _rows;

	private static HarmonyMethod Hook(string name) => new(typeof(SeedReplayRecorder), name);

	private static void Begin()
	{
		if (!_armed)
		{
			return;
		}
		_rows = [];
		Items.Clear();
		Buildings.Clear();
		_recording = true;
	}

	private static string Point(Component component)
	{
		var point = component.transform.position;
		return FormattableString.Invariant($"{point.x:F3} {point.y:F3}");
	}

	private static void ItemPlaced(Item __instance)
	{
		if (_recording)
		{
			Items[__instance] = Point(__instance);
		}
	}

	private static void BuildingPlaced(BuildingEntity __instance)
	{
		if (_recording)
		{
			Buildings[__instance] = Point(__instance);
		}
	}

	private static void End()
	{
		if (!_recording)
		{
			return;
		}
		_recording = false;
		var rows = new List<string>();
		var world = WorldGeneration.world;
		var blocks = (ushort[,])AccessTools.Field(typeof(WorldGeneration), "worldBlocks").GetValue(world);
		var fluid = FluidManager.main.fluid;
		var service = CuoBootstrap.Services?.GetService(typeof(IWorldControl)) as IWorldControl;
		var layer = service?.WorldParams;
		rows.Add($"layer {layer?.Seed} {layer?.EndlessLoops} {layer?.BiomeDepth} {layer?.BiomeOverride} {blocks.GetLength(0)} {blocks.GetLength(1)}");
		foreach (var modifier in LayerModifier.availableModifiers.Where(m => m.active))
		{
			rows.Add("modifier " + modifier.modifierIndex.ToString(CultureInfo.InvariantCulture));
		}
		AddCells(rows, "terrain", blocks);
		AddCells(rows, "fluid", fluid);
		foreach (var building in Object.FindObjectsOfType<BuildingEntity>(true))
		{
			var point = Buildings.TryGetValue(building, out var initial) ? initial : Point(building);
			rows.Add(FormattableString.Invariant($"{(building.animal ? "animal" : "building")} {building.id} {point} {building.health:R}"));
		}
		// Continued runs can reattach a player's existing inventory during generation.
		// Group carried copies separately so their own wear never counts as new loot.
		var binding = AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.Items.ItemWorldSync");
		var standalone = (Func<Item, bool>)AccessTools.Method(binding, "IsStandaloneWorldItem").CreateDelegate(typeof(Func<Item, bool>));
		var proxy = (Func<Item, bool>)AccessTools.Method(binding, "IsDisplayProxy").CreateDelegate(typeof(Func<Item, bool>));
		foreach (var pair in Items)
		{
			var item = pair.Key;
			if (item == null)
			{
				continue;
			}
			var parent = item.ParentContainer();
			var outer = item;
			while (outer.ParentContainer() is { } bag && bag.TryGetComponent<Item>(out var next))
			{
				outer = next;
			}
			var group = standalone(outer) && !proxy(outer) ? "item" : "carried";
			var inside = parent == null ? "-" : parent.GetComponent<Item>()?.id;
			var row = FormattableString.Invariant($"{group} {item.id} {pair.Value} {item.condition:R} {inside}");
			if (item.TryGetComponent<WaterContainerItem>(out var liquid) && liquid.stack != null)
			{
				foreach (var stack in liquid.stack)
				{
					row += FormattableString.Invariant($" {stack.liquidId}={stack.amount:R}");
				}
			}
			if (item.TryGetComponent<PlushScript>(out var plush))
			{
				row += " plush=" + plush.index.ToString(CultureInfo.InvariantCulture);
			}
			if (item.TryGetComponent<NonDescriptCan>(out var can))
			{
				row += FormattableString.Invariant($" can={can.foodValue:R},{can.fatValue:R},{can.waterValue:R},{can.happinessValue:R},{can.sicknessValue:R}");
				if (can.liquidIds != null && can.liquidWeights != null)
				{
					for (var i = 0; i < can.liquidIds.Count; i++)
					{
						row += FormattableString.Invariant($" {can.liquidIds[i]}={can.liquidWeights[i]:R}");
					}
				}
			}
			rows.Add(row);
		}
		rows.Sort(StringComparer.Ordinal);
		_rows = rows.ToArray();
		Items.Clear();
		Buildings.Clear();
	}

	// Retain the full tables as row bands so comparisons can locate changed regions.
	private static void AddCells(List<string> rows, string kind, Array cells)
	{
		var length = Buffer.ByteLength(cells);
		const int size = 16384;
		var buffer = new byte[size];
		for (var start = 0; start < length; start += size)
		{
			var count = Math.Min(size, length - start);
			Buffer.BlockCopy(cells, start, buffer, 0, count);
			rows.Add(FormattableString.Invariant($"{kind} {start:D8} {Convert.ToBase64String(buffer, 0, count)}"));
		}
	}
}
