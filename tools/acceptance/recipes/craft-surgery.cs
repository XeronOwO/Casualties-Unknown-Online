// recipe: craft-surgery
// args: mode=s
// serves: casualtiescraft-integration
// returns: ok, alive, reading, text, intelligence, known, chip, unchipped, removed, blood, kit, charge, cognition, blocked, moving, pose, light, patient, x, y, hand, items, error
// The fixture supplies skill, gear and a transfusion. Normal use still goes through the checklist and building.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
	System.Type bindings = null;
	foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) {
		if (assembly.GetName().Name == "CasualtiesCraft") bindings = assembly.GetType("CasualtiesCraft.GameBindings");
	}
	if (bindings == null) return "{\"ok\":false,\"error\":\"no-mod\"}";
	var mod = bindings.GetProperty("Active", flags).GetValue(null);
	if (mod == null) return "{\"ok\":false,\"error\":\"inactive\"}";
	if (mode == "close") ScrollableText.ForceClose();
	if (mode == "reader") body.skills.INT = 21;
	if (mode == "prepare") {
		if (body.HoldingItem(0) || body.HoldingItem(1)) return "{\"ok\":false,\"error\":\"occupied\"}";
		body.skills.INT = 25;
		var sync = mod.GetType().GetProperty("BloodSync", flags).GetValue(mod);
		sync.GetType().GetMethod("Infuse",flags).Invoke(sync, new object[]{5000f * body.bloodScale});
		foreach (var name in new[]{"extracorporealcirculationdevice","nutrientsupplydevice","chipjammer"}) {
			var device = Utils.Create(name,body.transform.position,0f).GetComponent<Item>();
			var old = body.GetWearableBySlotID(device.Stats.wearSlotId);
			if (old != null) body.DropWearable(old);
			var battery = name == "extracorporealcirculationdevice" ? "largebattery" : name == "chipjammer" ? "mediumbattery" : "smallbattery";
			var cell = Utils.Create(battery,body.transform.position,0f).GetComponent<Item>();
			cell.condition = 1f;
			device.battery.LoadBattery(cell);
			body.PickUpItem(device,0,true);
			body.WearWearable(device);
			if (!body.HasWearable(device) || !device.battery.hasBattery) return "{\"ok\":false,\"error\":\"failed-to-equip\"}";
		}
		var pack = Utils.Create("brainsurgerykit", body.transform.position, 0f).GetComponent<Item>();
		pack.condition = 1f;
		body.PickUpItem(pack,0,true);
		body.handSlot = 0;
	}
	var known = (bool)mod.GetType().GetProperty("SurgeryUnlocked",flags).GetValue(mod);
	var journal = mod.GetType().GetProperty("Journal",flags).GetValue(mod);
	var removed = (bool)journal.GetType().GetProperty("ChipRemoved",flags).GetValue(journal);
	var reserve = mod.GetType().GetProperty("Blood",flags).GetValue(mod);
	var volume = (float)reserve.GetType().GetProperty("Volume",flags).GetValue(reserve);
	var read = UnityEngine.Object.FindObjectOfType<ScrollableText>();
	var text = read == null ? "" : (string)typeof(ScrollableText).GetField("desiredText",flags).GetValue(read);
	var kit = -1f;
	var chip = 0;
	var items = new System.Collections.Generic.List<string>();
	var charge = new System.Collections.Generic.List<float>();
	foreach (var item in body.GetAllItemsThorough()) {
		items.Add(item.id);
		if (item.id == "brainsurgerykit") kit = item.condition;
		if (item.id == "brain_chip") chip++;
		if (item.id == "extracorporealcirculationdevice" || item.id == "nutrientsupplydevice" || item.id == "chipjammer") charge.Add(item.condition);
	}
	var light = false;
	var patient = false;
	foreach (var entity in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
		if (entity.id != "asepticoperatingtable_building") continue;
		var lamp = entity.transform.Find("OperatingLight");
		light |= lamp != null && lamp.gameObject.activeInHierarchy;
		foreach (var comp in entity.GetComponents<UnityEngine.MonoBehaviour>()) {
			if (comp == null || comp.GetType().Name != "OperatingTable") continue;
			var state = comp.GetType().GetProperty("State",flags).GetValue(comp);
			patient |= (ulong)state.GetType().GetProperty("Patient",flags).GetValue(state) != 0;
		}
	}
	var hand = body.GetItem(body.handSlot);
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true,alive=body.alive,reading=ScrollableText.textExists,text,intelligence=body.skills.INT,known,
		chip,unchipped=WorldGeneration.unchipped,removed,blood=volume,kit,charge,cognition=body.consciousness,blocked=camera.blockItemUsage,
		moving=!body.forceNoMovement,pose=body.bodyAnimator.enabled,light,patient,x=body.transform.position.x,y=body.transform.position.y,
		hand=hand == null ? "" : hand.id,items });
}))()
