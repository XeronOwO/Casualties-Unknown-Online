using UnityEngine;

namespace CasualtiesCraft;

/// <summary>Apply a host-approved loadout on the recipient. Occupied slots leave the new gear at the drop point.</summary>
internal sealed class CraftLoadout(Vector2 point, Body? body)
{
	internal static bool InWorld(float x, float y) =>
		Mathf.Abs(x) < WorldGeneration.world.halfWidth && Mathf.Abs(y) < WorldGeneration.world.halfHeight;

	internal static void Give(CasualtiesCraftMod mod, string action, float amount, float x, float y, bool equip)
	{
		var body = equip ? PlayerCamera.main.body : null;
		var loadout = new CraftLoadout(new Vector2(x, y), body);
		switch (action)
		{
			case "setvolume":
			case "addvolume":
			case "remove":
				mod.BloodSync.SetVolume(amount, action == "addvolume");
				break;
			case CraftCommands.Prepare:
				loadout.Prepare(mod);
				break;
			case CraftCommands.Supplies:
				loadout.Supplies();
				break;
			case "level_18":
			case "level_21":
			case "level_25":
				loadout.Level(action == "level_18" ? 18 : action == "level_21" ? 21 : 25);
				break;
		}
	}

	private void Level(int level, bool intelligenceOnly = false)
	{
		if (body == null)
		{
			return;
		}
		// AddExp applies character and world multipliers. These commands request exact levels.
		var skills = body.skills;
		skills.INT = level;
		if (!intelligenceOnly)
		{
			skills.STR = level;
			skills.RES = level;
		}
		skills.UpdateExpBoundaries();
		skills.expINT = skills.minINT;
		if (!intelligenceOnly)
		{
			skills.expSTR = skills.minSTR;
			skills.expRES = skills.minRES;
		}
	}

	private Item Create(string id, string? battery = null)
	{
		var item = Utils.Create(id, point, 0).GetComponent<Item>();
		if (battery != null && !item.battery.hasBattery)
		{
			var cell = Create(battery);
			cell.condition = 1;
			cell.favourited = true;
			item.battery.LoadBattery(cell);
		}
		return item;
	}

	private void Carry(Item item, int slot)
	{
		if (body != null && slot < body.slots.Length && !body.HoldingItem(slot))
		{
			body.PickUpItem(item, slot, true);
		}
	}

	private void Wear(Item item)
	{
		if (body != null && body.GetWearableBySlotID(item.Stats.wearSlotId) == null)
		{
			body.WearWearable(item);
		}
	}

	private void Pack(Item bag, params string[] ids)
	{
		foreach (var id in ids)
		{
			bag.container.LoadItem(Create(id));
		}
	}

	private void Stock(Item bag, string id, int count)
	{
		for (var i = 0; i < count; i++)
		{
			bag.container.LoadItem(Create(id));
		}
	}

	private Item Fill(string id, params (string Liquid, int Amount)[] contents)
	{
		var item = Create(id);
		var vessel = item.GetComponent<WaterContainerItem>();
		vessel.DrainAll();
		foreach (var (liquid, amount) in contents)
		{
			vessel.AddLiquid(liquid, amount);
		}
		return item;
	}

	private void Prepare(CasualtiesCraftMod mod)
	{
		Carry(Create("brainsurgerykit"), 0);
		Wear(Create("extracorporealcirculationdevice", "largebattery"));
		Wear(Create("nutrientsupplydevice", "smallbattery"));
		Wear(Create("chipjammer", "mediumbattery"));
		if (body != null)
		{
			PlayerCamera.main.UpdateWearables();
			Level(21, intelligenceOnly: true);
			mod.BloodSync.SetVolume(5000 * body.bloodScale + 1);
		}
	}

	private void Supplies()
	{
		var tools = Create("largegravbag", "largebattery");
		var rifle = Create("rifle");
		var gun = rifle.GetComponent<GunScript>();
		gun.hasMag = true;
		gun.roundsInMag = 30;
		tools.container.LoadItem(rifle);
		Pack(tools, "flashlight", "scaffoldingpack", "climbingrope", "climbingrope", "spacedrain",
			"fueldispenser", "lockpickingkit", "workbench");
		tools.container.LoadItem(Fill("waterbottle"));
		Carry(tools, 3);

		var medicine = Create("largegravbag", "largebattery");
		foreach (var drug in new[] { "painkillers", "antirad", "antibiotics" })
		{
			medicine.container.LoadItem(Fill("smallmedicinebottle", (drug, 200)));
		}
		Pack(medicine, "naltrexone", "braingrow", "amiodarone", "sodiumnitroprusside", "vasopressin", "naloxone");
		foreach (var drug in new[] { "procoagulant", "streptokinase", "antiserum" })
		{
			medicine.container.LoadItem(Fill("quantitativeinjector", (drug, 200)));
		}
		Pack(medicine, "alginate", "alginate", "adhesivebandage", "adhesivebandage", "tourniquet", "tourniquet",
			"medicalsuture", "tweezers", "chestdrain");
		Carry(medicine, 4);

		var camp = Create("largegravbag", "largebattery");
		for (var i = 0; i < 2; i++)
		{
			camp.container.LoadItem(Fill("transparentsyringe", ("concentratednutrientsolution", 200)));
		}
		Pack(camp, "manualdefibrillator", "lrd", "bloodbag", "cleantowel");
		camp.container.LoadItem(Fill("transparentspraybottle", ("reliefcream", 300)));
		Pack(camp, "portablegrill", "sleepingbag");
		Carry(camp, 5);

		Outfit();
		Materials();
		Wear(Create("riothelmet"));
		Wear(Create("safetyglasses"));
		Wear(Create("mindrebootdevice", "smallbattery"));
		foreach (var id in new[] { "autopump", "enhancedlimbwraps", "tacticalgloves", "kneepads", "tacticalboots", "scarf" })
		{
			Wear(Create(id));
		}
		Carry(Create("neuralbooster"), 0);
		Carry(Create("soothingcrystalshard"), 1);
		if (body != null)
		{
			PlayerCamera.main.UpdateWearables();
			Level(25);
		}
	}

	private void Outfit()
	{
		var jetpack = Create("jetpack");
		Pack(jetpack, "titaniumpickaxe");
		Wear(jetpack);
		var rig = Create("traumarig");
		rig.container.LoadItem(Create("antigravcoil", "mediumbattery"));
		Pack(rig, "splint", "icepack", "lantern", "combatpen", "combatpen", "bruisekit", "bruisekit",
			"plasticbandage", "plasticbandage", "boneweldingtool", "antidepressants");
		for (var i = 0; i < 4; i++)
		{
			var magazine = Create("riflemagazine");
			magazine.GetComponent<AmmoScript>().rounds = 30;
			rig.container.LoadItem(magazine);
		}
		Wear(rig);
		var belt = Create("rechargebelt");
		belt.container.LoadItem(Create("electricmachete", "mediumbattery"));
		var shotgun = Create("shotgun");
		var gun = shotgun.GetComponent<GunScript>();
		gun.roundsInMag = gun.magCapacity;
		belt.container.LoadItem(shotgun);
		Pack(belt, "titaniummultitool", "wrench", "watch", "geigercounter", "plushie");
		Wear(belt);
		var pouch = Create("legpouch");
		pouch.container.LoadItem(Create("antigravcoil", "mediumbattery"));
		pouch.container.LoadItem(Fill("makeshiftwaterjug", ("fuel", 2000)));
		pouch.container.LoadItem(Fill("makeshiftwaterjug", ("blood", 2000)));
		pouch.container.LoadItem(Fill("saline", ("biochem", 750)));
		pouch.container.LoadItem(Fill("saline"));
		pouch.container.LoadItem(Fill("saline", ("lrdserum", 375)));
		Wear(pouch);
	}

	private void Materials()
	{
		var cells = Create("batterypack");
		Stock(cells, "smallbattery", 4);
		Stock(cells, "mediumbattery", 3);
		Stock(cells, "largebattery", 2);
		Wear(cells);
		Wear(Fill("liquidmaterialpack", ("fat", 150), ("disinfectant", 100), ("soap", 100), ("fentanyl", 20),
			("hotsauce", 100), ("redblood", 500), ("mindwipe", 30)));
		var materials = Create("materialpouch");
		Stock(materials, "titaniumsheet", 6);
		Stock(materials, "scrappanel", 6);
		Stock(materials, "scraptube", 3);
		Stock(materials, "bundleofwires", 6);
		Stock(materials, "nails", 2);
		Stock(materials, "flammablepowder", 4);
		Stock(materials, "canvas", 4);
		Stock(materials, "string", 2);
		Stock(materials, "woodpanel", 3);
		Stock(materials, "flexiglass", 2);
		Stock(materials, "circuitboard", 2);
		Pack(materials, "lighter");
		Wear(materials);
		var bandolier = Create("bandolier");
		Stock(bandolier, "12gauge", 60);
		Wear(bandolier);
	}
}
