using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesCraft;

/// <summary>Only the BepInEx shell creates the native bridge. State belongs to the enabled CUO instance.</summary>
internal sealed class GameBindings
{
	private static CasualtiesCraftMod? _active;
	private bool _patched;
	private bool _lastOrder;

	internal string ItemName(string path, bool liquid) =>
		Locale.currentLang == null ? path : liquid ? Locale.GetOther(path) : Locale.GetItem(path);

	internal void Activate(CasualtiesCraftMod mod)
	{
		if (!_patched)
		{
			new Harmony(Catalog.ModId).PatchAll(typeof(GameBindings).Assembly);
			_patched = true;
		}
		_lastOrder = mod.ReorderWearables.Value;
		_active = mod;
	}

	internal void Update(CasualtiesCraftMod mod)
	{
		if (_lastOrder != mod.ReorderWearables.Value)
		{
			_lastOrder = mod.ReorderWearables.Value;
			if (PlayerCamera.main != null && PlayerCamera.main.body != null)
			{
				PlayerCamera.main.UpdateWearables();
			}
		}
	}

	internal void Deactivate(CasualtiesCraftMod mod)
	{
		if (_active == mod)
		{
			_active = null;
		}
	}

	[HarmonyPatch(typeof(CraftingQuality), "get_LocaleName")]
	private static class QualityName
	{
		private static bool Prefix(CraftingQuality __instance, ref string __result)
		{
			if (_active == null || __instance.id is not (Catalog.ModId + ":crafting" or Catalog.ModId + ":precisioncrafting"))
			{
				return true;
			}

			__result = _active.Translate("quality", __instance.id.Substring(Catalog.ModId.Length + 1));
			return false;
		}
	}

	// Change only the list the inventory draws. The game also enumerates
	// wearables while saving and when searching for usable equipment.
	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.UpdateWearables))]
	private static class WearableDisplay
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var source = AccessTools.Method(typeof(Body), nameof(Body.GetAllWearables));
			var display = AccessTools.Method(typeof(WearableDisplay), nameof(Read));
			foreach (var instruction in instructions)
			{
				if (instruction.Calls(source))
				{
					instruction.opcode = OpCodes.Call;
					instruction.operand = display;
				}
				yield return instruction;
			}
		}

		private static List<Item> Read(Body body)
		{
			var rows = body.GetAllWearables();
			if (_active?.ReorderWearables.Value != true)
			{
				return rows;
			}

			var containers = new List<Item>();
			var batteries = new List<Item>();
			var others = new List<Item>();
			foreach (var item in rows)
			{
				if (item.container || item.GetComponent<WaterContainerItem>())
				{
					containers.Add(item);
				}
				else if (item.battery)
				{
					batteries.Add(item);
				}
				else
				{
					others.Add(item);
				}
			}
			containers.AddRange(batteries);
			others.InsertRange(others.Count / 2, containers);
			return others;
		}
	}
}
