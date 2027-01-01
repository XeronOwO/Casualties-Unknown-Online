using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesCraft;

/// <summary>Only the BepInEx shell creates the native bridge. State belongs to the enabled CUO instance.</summary>
internal sealed class GameBindings(BloodSession blood)
{
	private static CasualtiesCraftMod? _active;
	internal static CasualtiesCraftMod? Active => _active;
	internal static bool Playing => WorldGeneration.world != null && WorldGeneration.world.worldExists
		&& !WorldGeneration.world.generatingWorld && PlayerCamera.main != null && PlayerCamera.main.body != null;
	internal static BloodDisplay? Display => _active?.Game?._display;
	private readonly BloodDisplay _display = new(blood);
	internal List<WallCharge> Charges { get; } = [];
	internal List<LimeNote> Notes { get; } = [];
	internal List<OperatingTable> Tables { get; } = [];
	internal BowArtwork Bows { get; } = new();
	private bool _patched;
	private bool _lastOrder;
	private SurgeryCourse? _course;
	private Body? _recovered;

	internal bool Begin(CasualtiesCraftMod mod, OperatingTable table)
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		if (_course != null || body == null || !body.conscious || mod.Journal.ChipRemoved || WorldGeneration.unchipped
			|| !body.HoldingItem(body.handSlot) || Vector2.Distance(table.transform.position, body.transform.position) >= 6)
		{
			return false;
		}
		var kit = body.GetItem(body.handSlot);
		if (kit.id != SurgeryActions.Kit || !SurgeryActions.Assess(mod, body, kit, table.Condition).CanStart)
		{
			return false;
		}
		_course = new SurgeryCourse(mod, body, table, kit);
		return true;
	}

	internal void RecoverChip(CasualtiesCraftMod mod)
	{
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		if (body == null || !body.alive || WorldGeneration.world == null)
		{
			return;
		}
		WorldGeneration.world.SetUnchipped(true);
		_recovered = body;
		body.AutoPickUpItem(Utils.Create("brain_chip", body.transform.position, 0).GetComponent<Item>());
		PlayerCamera.main!.DoAlert(mod.Translate("other", "brainsurgery_success"), false);
		body.StartCoroutine(React());

		IEnumerator React()
		{
			body.talker.Talk(mod.Translate("other", "brainsurgery_success_talk1"));
			yield return new WaitUntil(() => body == null || body.talker.FinishedTalking());
			yield return new WaitForSecondsRealtime(1);
			if (body != null && body.alive)
			{
				body.talker.Talk(mod.Translate("other", "brainsurgery_success_talk2"));
			}
		}
	}

	internal void Impact(CasualtiesCraftMod mod, ulong victim, int patient, int index, float x, float y, float dx, float dy, float damage)
	{
		var point = new Vector2(x, y);
		Sound.Play("gore" + Random.Range(1, 6), point);
		if (victim == 0)
		{
			WorldGeneration.CreateDamageNumber(point, (int)damage);
			return;
		}
		// Only the struck player owns the live body. Remote clones never apply a second wound.
		if (mod.Context.Session.LocalSteamId != victim || PlayerCamera.main == null || PlayerCamera.main.body == null)
		{
			return;
		}
		var body = PlayerCamera.main.body;
		if (body.GetInstanceID() != patient || !body.alive || (uint)index >= body.limbs.Length
			|| body.limbs[index] == null || body.limbs[index].dismembered)
		{
			return;
		}
		var limb = body.limbs[index];
		var impulse = new Vector2(dx, dy).normalized * 15f;
		body.rb.velocity += impulse;
		body.lastTimeStepVelocity += impulse;
		var wound = damage / limb.GetArmorReduction();
		limb.pain += Random.Range(0.4f, 0.5f) * wound;
		body.adrenaline = 100f;
		limb.skinHealth -= Random.Range(0.3f, 0.5f) * wound;
		limb.muscleHealth -= Random.Range(0.1f, 0.2f) * wound;
		limb.bleedAmount += Random.Range(0.15f, 0.2f) * wound;
		limb.shrapnel++;
		limb.DamageWearables(0.01f * damage);
		if (limb.isVital || limb.isHead)
		{
			body.internalBleeding += Random.Range(0.09f, 0.11f) * wound;
		}
		if (Random.value < 0.001f * damage)
		{
			limb.BreakBone();
		}
		if (limb.isHead)
		{
			body.consciousness = 0f;
			body.brainHealth -= Random.Range(0.05f, 0.3f) * wound;
			if (Random.value < 0.002f * damage)
			{
				body.Disfigure();
			}
			else
			{
				body.RemoveEye();
			}
		}
	}

	internal bool HasNote(float x, float y)
	{
		var point = new Vector2(x, y);
		foreach (var note in Notes)
		{
			if (note != null && ((Vector2)note.transform.position - point).sqrMagnitude < 0.01f)
			{
				return true;
			}
		}
		return false;
	}

	internal OperatingTable? NearestTable(Vector2 point, float range)
	{
		OperatingTable? best = null;
		foreach (var table in Tables)
		{
			if (table == null || !table.Active)
			{
				continue;
			}
			var distance = Vector2.Distance(point, table.transform.position);
			if (distance < range)
			{
				best = table;
				range = distance;
			}
		}
		return best;
	}

	internal void LearnSurgery(CasualtiesCraftMod mod, bool award)
	{
		var camera = PlayerCamera.main;
		if (camera != null && camera.body != null)
		{
			if (award)
			{
				camera.body.skills.AddExp(2, 500);
			}
			camera.DoAlert(mod.Translate("other", "brainsurgery_unlock"), false);
		}
	}

	internal void TouchCharge(string action, float x, float y)
	{
		var point = new Vector2(x, y);
		foreach (var charge in Charges)
		{
			if (charge != null && ((Vector2)charge.transform.position - point).sqrMagnitude < 0.0001f)
			{
				charge.Apply(action);
				return;
			}
		}
	}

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
		StoryNotes.Load();
	}

	internal void Update(CasualtiesCraftMod mod)
	{
		mod.Buildings.Update();
		_display.Update();
		if (_course != null)
		{
			var course = _course;
			var running = false;
			try
			{
				running = course.Tick();
			}
			finally
			{
				if (!running)
				{
					_course = null;
					course.End(!course.Finished);
				}
			}
		}
		if (!mod.Journal.ChipRemoved)
		{
			_recovered = null;
		}
		else if (PlayerCamera.main != null && PlayerCamera.main.body != null && _recovered != PlayerCamera.main.body
			&& WorldGeneration.world != null && WorldGeneration.world.worldExists && !WorldGeneration.world.generatingWorld)
		{
			WorldGeneration.world.SetUnchipped(true);
			_recovered = PlayerCamera.main.body;
		}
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
			_course?.End(true);
			_course = null;
			_recovered = null;
			_active = null;
			StoryNotes.Clear();
			_display.Clear();
			Charges.Clear();
			Notes.Clear();
			foreach (var table in Tables)
			{
				if (table != null)
				{
					table.Release(table.State.Patient);
				}
			}
			Tables.Clear();
			Bows.Clear();
		}
	}

	internal void Taste(IModLiquidEffectContext dose)
	{
		if (dose.NativeObject != null && dose.NativeObject.TryGetComponent<Body>(out var body) && body.talker != null)
		{
			body.talker.EatBad();
		}
	}

	internal void EatNeutral(IModLiquidEffectContext dose, float food, float weight)
	{
		// The two-argument overload treats food as type 1 and penalizes one character.
		if (dose.NativeObject != null && dose.NativeObject.TryGetComponent<Body>(out var body))
		{
			body.Eat(food, weight, 0);
		}
	}

	[HarmonyPatch(typeof(Body), "Update")]
	private static class BloodSupply
	{
		private static void Prefix(Body __instance)
		{
			if (_active == null || !Playing || PlayerCamera.main.body != __instance || !__instance.alive)
			{
				return;
			}

			var reserve = _active.Blood;
			if (!reserve.Active)
			{
				return;
			}
			var canBreathe = __instance.breathing && (!__instance.inWater || __instance.hasScubaGear);
			reserve.Advance(Time.deltaTime, __instance.bloodScale, canBreathe, __instance.respiratoryRate,
				__instance.bloodOxygen, out var boost, out var transfer);
			__instance.respiratoryRate += boost;
			__instance.stamina += boost;
			__instance.fibrillationProgress -= 0.3f * boost;
			__instance.bloodOxygen += transfer;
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
