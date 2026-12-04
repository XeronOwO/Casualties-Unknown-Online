// recipe: blood-draw
// args: mode=s id=s ml=n
// serves: medical-blood-draw
// Stages the native bag before pickup, reads the actual focus/centre and bag, and reads host item facts.
// The initial pointer pickup is substituted by the native drag bracket; drag-release runs the game's release.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var invariant = System.Globalization.CultureInfo.InvariantCulture;
	var number = new System.Func<float, string>(value => value.ToString("0.######", invariant));
	var flag = new System.Func<bool, string>(value => value ? "true" : "false");
	var error = new System.Func<string, string>(reason => "{\"ok\":false,\"error\":\"" + reason + "\"}");
	if (!ulong.TryParse({{s:id}}, out var id)) return error("bad-id");
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return error("no-body");
	var body = camera.body;
	if (mode == "body") return "{\"ok\":true,\"blood\":" + number(body.bloodVolume) + ",\"alive\":" + flag(body.alive) + ",\"conscious\":" + flag(body.conscious) + "}";
	var instanceType = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId);
	if (mode == "close-view") {
		var view = instanceType.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
		var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
		var focused = (ulong)view.GetProperty("FocusedSteamId", flags).GetValue(null, null);
		if (focused != 0 && focused != id) return error("different-backpack-focus");
		if (focused == id && id != 0) view.GetMethod("Close", flags).Invoke(null, null);
		return "{\"ok\":true}";
	}
	if (mode == "focus") {
		var view = instanceType.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
		var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
		var focused = (ulong)view.GetProperty("FocusedSteamId", flags).GetValue(null, null);
		var readOnly = (bool)view.GetProperty("IsReadOnly", flags).GetValue(null, null);
		var centre = camera.radialCircle.transform.position;
		var ready = camera.radialMenu.gameObject.activeInHierarchy && camera.radialMenu.localScale.x > PlayerCamera.inventoryUseLeniency;
		var centerTest = instanceType.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.DragUseCenter", true).GetMethod("IsUnderPointer", flags);
		var under = (bool)centerTest.Invoke(null, new object[] { camera });
		var dragId = camera.dragItem == null ? null : camera.dragItem.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return "{\"ok\":true,\"focus\":\"" + focused + "\",\"readOnly\":" + flag(readOnly) + ",\"radial\":" + flag(camera.radialOpen)
			+ ",\"ready\":" + flag(ready) + ",\"under\":" + flag(under) + ",\"drag\":\"" + (dragId == null ? 0UL : dragId.Id) + "\",\"scale\":" + number(camera.radialMenu.localScale.x)
			+ ",\"x\":" + number(centre.x) + ",\"y\":" + number(centre.y) + ",\"width\":" + UnityEngine.Screen.width + ",\"height\":" + UnityEngine.Screen.height + "}";
	}
	if (mode == "kernel") {
		var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
		var facts = services?.GetService(typeof(CasualtiesUnknownOnline.Application.Kernel.IKernelItemFacts)) as CasualtiesUnknownOnline.Application.Kernel.IKernelItemFacts;
		var entry = facts?.FindItem(id);
		if (!entry.HasValue) return error("no-authoritative-bag");
		var row = entry.Value;
		var stacks = row.Data.Liquids;
		var bloodOnly = stacks.Count == 0 || stacks.Count == 1 && stacks[0].LiquidId == "blood";
		return "{\"ok\":true,\"owner\":\"" + row.Location.Owner.Value + "\",\"location\":\"" + row.Location.Kind
			+ "\",\"bloodOnly\":" + flag(bloodOnly) + ",\"ml\":" + number(stacks.Count == 1 ? stacks[0].Amount : 0f) + "}";
	}
	if (mode == "grant") {
		var ml = (float)({{n:ml}});
		if (ml != 0f && ml != 250f) return error("bad-fixture-dose");
		var slot = -1;
		for (int i = 0; i < body.slots.Length; i++) if (body.slots[i] != null && body.slots[i].canPickUp && !body.HoldingItem(i)) { slot = i; break; }
		if (slot < 0) return error("no-free-slot");
		var bag = Utils.Create("bloodbag", body.transform.position, 0f)?.GetComponent<Item>();
		var liquid = bag == null ? null : bag.GetComponent<WaterContainerItem>();
		if (liquid == null) return error("no-bag-liquid-container");
		liquid.DrainAll();
		if (ml > 0f) liquid.AddLiquid("blood", ml);
		body.PickUpItem(bag, slot, true);
		var marker = bag.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (marker == null || marker.Id == 0 || body.GetItem(slot) != bag) return error("pickup-did-not-bind-bag");
		return "{\"ok\":true,\"id\":\"" + marker.Id + "\"}";
	}
	if (mode == "clear-drag") {
		var marker = camera.dragItem == null ? null : camera.dragItem.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (marker != null && marker.Id == id) camera.dragItem = null;
		return "{\"ok\":true}";
	}
	Item item;
	if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out item) || item == null || !item.transform.IsChildOf(body.transform)) return error("bag-not-carried");
	var water = item.GetComponent<WaterContainerItem>();
	if (water == null || item.id != "bloodbag") return error("not-bloodbag");
	if (mode == "hold") {
		if (camera.dragItem != null) return error("drag-already-held");
		var start = typeof(PlayerCamera).GetField("clickPos", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
		start.SetValue(camera, (UnityEngine.Vector2)UnityEngine.Input.mousePosition);
		camera.dragItem = item;
	}
	return "{\"ok\":true,\"ml\":" + number(water.CurrentTotal) + ",\"bloodMl\":" + number(water.AmountOf("blood")) + ",\"space\":" + number(water.SpaceLeft) + "}";
}))()
