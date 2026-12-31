// recipe: remote-bag-view
// args: open=s ids=s
// serves: two-member-container-transfer
// returns: ok, open, panel, buttons, proxies, error
// Select the displayed container once. Reads after the transfer must never repopulate the panel.
((System.Func<string>)(() => {
	var requested = {{s:open}};
	var ids = new System.Collections.Generic.HashSet<string>({{s:ids}}.Split(','));
	var camera = PlayerCamera.main;
	if (camera == null) return "{\"ok\":false,\"error\":\"no-camera\"}";
	var marker = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var key = marker.GetField("Id", flags);
	var player = marker.GetField("OwnerSteamId", flags);
	if (requested.Length != 0) {
		var selected = false;
		foreach (InvButton button in UnityEngine.Object.FindObjectsOfType(typeof(InvButton))) {
			var item = button.GetItem();
			var proxy = item == null ? null : item.GetComponent(marker);
			if (proxy == null || key.GetValue(proxy).ToString() != requested || item.container == null) continue;
			camera.OpenContainer(item.container);
			selected = true;
			break;
		}
		if (!selected) return "{\"ok\":false,\"error\":\"missing-bag-button\"}";
	}
	var proxies = new System.Collections.Generic.List<object>();
	foreach (UnityEngine.Component proxy in UnityEngine.Object.FindObjectsOfType(marker, true)) {
		var id = key.GetValue(proxy).ToString();
		if (!ids.Contains(id)) continue;
		var above = proxy.transform.parent;
		var bag = above == null ? null : above.GetComponent(marker);
		proxies.Add(new { id, owner = player.GetValue(proxy).ToString(), parent = bag == null ? "" : key.GetValue(bag).ToString() });
	}
	var current = camera.currentContainer == null ? null : camera.currentContainer.GetComponent(marker);
	var buttons = new System.Collections.Generic.List<string>();
	foreach (var entry in camera.containerUnloadButtons) {
		var child = entry == null || !entry.activeInHierarchy ? null : entry.GetComponent<InvButton>().refItem;
		var part = child == null || current == null || child.transform.parent != camera.currentContainer.transform ? null : child.GetComponent(marker);
		buttons.Add(part == null ? "" : key.GetValue(part).ToString());
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, open = current != null && camera.containerMenu.activeInHierarchy,
		panel = current == null ? "" : key.GetValue(current).ToString(), buttons, proxies });
}))()
