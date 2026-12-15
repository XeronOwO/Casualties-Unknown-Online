// recipe: flare-state
// args: side=s
// Compare an owner's real slot item and the other client's rendered copy by their shared item ID.
((System.Func<string>)(() => {
	var proxy = {{s:side}} == "proxy";
	var owner = PlayerCamera.main.body;
	var markerType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId, CasualtiesUnknownOnline.GameAdapter");
	var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	FlareScript selected = null;
	string id = "";
	foreach (var flare in UnityEngine.Object.FindObjectsOfType<FlareScript>(true)) {
		var item = flare.GetComponent<Item>();
		var marker = flare.GetComponent(markerType);
		if (item == null || (proxy ? marker == null : !owner.HoldingItem(item))) continue;
		if (selected != null) return "{\"ok\":false,\"error\":\"multiple-flares\"}";
		selected = flare;
		if (proxy) id = markerType.GetField("Id", flags).GetValue(marker).ToString();
		else {
			var instance = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			if (instance != null) id = instance.Id.ToString();
		}
	}
	if (selected == null) return "{\"ok\":false,\"error\":\"no-flare\"}";
	var source = selected.GetComponent<Item>();
	var light = selected.GetComponent("Light2D") as UnityEngine.Behaviour;
	if (light == null || selected.openSprite == null) return "{\"ok\":false,\"error\":\"missing-presentation\"}";
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, id, instance = selected.GetInstanceID(),
		activated = selected.activated, open = selected.GetComponent<SpriteRenderer>().sprite == selected.openSprite,
		lit = light.isActiveAndEnabled, decay = source.decayMultiplier, condition = source.condition });
}))()
