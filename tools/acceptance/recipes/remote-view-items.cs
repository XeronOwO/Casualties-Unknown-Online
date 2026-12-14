// recipe: remote-view-items
// args: mode=s target=s container=s item=s
// serves: remote-backpack-refresh, remote-liquid
// returns: ok, open, focused, container, panel, scale, buttons, compact, window, contents, error
// The owner loads / unloads known instances through native Container calls. The member opens
// that bag once through PlayerCamera.OpenContainer and reads only its visible unload buttons.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var target = ulong.Parse({{s:target}});
	var bagId = ulong.Parse({{s:container}});
	var itemId = ulong.Parse({{s:item}});
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "load" || mode == "unload" || mode == "reorder") {
		Item bag, child;
		if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(bagId, out bag)
			|| !CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(itemId, out child)
			|| !camera.body.HoldingItem(bag)) return "{\"ok\":false,\"error\":\"fixture-item-missing\"}";
		var box = bag.GetComponent<Container>();
		if (box == null) return "{\"ok\":false,\"error\":\"no-container\"}";
		if (mode == "reorder") {
			if (child.transform.parent != box.transform) return "{\"ok\":false,\"error\":\"wrong-container\"}";
			child.transform.SetAsLastSibling();
		} else if (mode == "load") {
			if (!camera.body.HoldingItem(child) || !box.CanHoldItem(child)) return "{\"ok\":false,\"error\":\"cannot-load\"}";
			box.LoadItem(child);
			if (child.transform.parent != box.transform) return "{\"ok\":false,\"error\":\"load-refused\"}";
		} else {
			if (child.transform.parent != box.transform) return "{\"ok\":false,\"error\":\"wrong-container\"}";
			box.UnloadItem(child, null);
			if (child.transform.parent != null) return "{\"ok\":false,\"error\":\"unload-refused\"}";
		}
		var contents = new System.Collections.Generic.List<string>();
		foreach (UnityEngine.Transform entry in box.transform) {
			if (entry.GetComponent<Item>() == null) continue;
			var instance = entry.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			contents.Add(instance == null ? "0" : instance.Id.ToString());
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, contents });
	}

	const System.Reflection.BindingFlags stat = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var view = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
	var marker = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
	var id = marker.GetField("Id", inst);
	var owner = marker.GetField("OwnerSteamId", inst);
	var focus = view.GetProperty("FocusedSteamId", stat);
	var isOpen = view.GetProperty("IsOpen", stat);
	if (mode == "close") {
		if ((ulong)focus.GetValue(null) == target) {
			camera.CloseContainer();
			view.GetMethod("Close", stat).Invoke(null, null);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !(bool)isOpen.GetValue(null) && !camera.containerMenu.activeSelf });
	}
	if (mode == "open") {
		if (!(bool)isOpen.GetValue(null)) {
			var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
			if (services == null) return "{\"ok\":false,\"error\":\"no-services\"}";
			var presentation = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IRemoteInventoryPresentation)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IRemoteInventoryPresentation;
			if (presentation == null || !presentation.OpenRemoteBackpack(target, "acceptance")) return "{\"ok\":false,\"error\":\"open-refused\"}";
		}
		var remote = view.GetProperty("FocusedBody", stat).GetValue(null) as Body;
		if (remote == null || (ulong)focus.GetValue(null) != target) return "{\"ok\":false,\"error\":\"wrong-focus\"}";
		foreach (var candidate in remote.GetComponentsInChildren<Container>(true)) {
			var m = candidate.GetComponent(marker);
			if (m == null || (ulong)owner.GetValue(m) != target || (ulong)id.GetValue(m) != bagId) continue;
			camera.OpenContainer(candidate);
			return "{\"ok\":true}";
		}
		return "{\"ok\":false,\"error\":\"bag-not-rendered\"}";
	}
	if (mode != "read") return "{\"ok\":false,\"error\":\"bad-mode\"}";
	var current = camera.currentContainer;
	var currentMarker = current == null ? null : current.GetComponent(marker);
	var compact = true;
	var window = new System.Collections.Generic.List<string>();
	foreach (var go in camera.containerUnloadButtons) {
		if (current == null || go == null || !go.activeInHierarchy || go.transform.parent != camera.contPopulate.transform) continue;
		var button = go.GetComponent<InvButton>();
		var item = button == null ? null : button.refItem;
		if (item == null || !button.itemImg.enabled || item.transform.parent != current.transform) continue;
		var position = go.GetComponent<UnityEngine.RectTransform>().anchoredPosition;
		var expected = new UnityEngine.Vector2(34.5f + window.Count % 3 * 66f, -34.5f - window.Count / 3 * 66f);
		if ((position - expected).sqrMagnitude > 0.01f) compact = false;
		var itemMarker = item.GetComponent(marker);
		if (itemMarker != null && (ulong)owner.GetValue(itemMarker) == target) window.Add(id.GetValue(itemMarker).ToString());
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, open = (bool)isOpen.GetValue(null), focused = focus.GetValue(null).ToString(),
		container = currentMarker != null && (ulong)owner.GetValue(currentMarker) == target ? id.GetValue(currentMarker).ToString() : "0",
		panel = camera.containerMenu.activeInHierarchy, scale = camera.containerMenu.transform.localScale.x,
		buttons = camera.containerUnloadButtons.Count, compact, window });
}))()
