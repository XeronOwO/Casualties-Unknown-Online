// recipe: remote-trade
// args: target=s
// serves: remote-trade
// returns: ok, frame, hit, x, y, item, favourite, swatch, focus, worn, trade, panel, bag, drag, denials, cue, recipient, credit, value, error
// Resolve the actual docked buttons without moving the ring or synthesising a raycast.
((System.Func<string>)(() => {
	var target = {{s:target}};
	var cam = PlayerCamera.main;
	if (cam == null || cam.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags stat = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var idOf = new System.Func<UnityEngine.Component, string>(obj => {
		if (obj == null) return "0";
		var proxy = obj.GetComponent("RemoteInventoryItemId");
		if (proxy != null) return proxy.GetType().GetField("Id", instance).GetValue(proxy).ToString();
		var marker = obj.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return marker == null ? "0" : marker.Id.ToString();
	});
	if (target == "wear") {
		Item item;
		if (!cam.body.FindByIdThorough("earmuffs", out item) || !item.Stats.wearable) return "{\"ok\":false,\"error\":\"no-earmuffs\"}";
		cam.body.WearWearable(item);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = cam.body.HasWearable(item), item = idOf(item) });
	}
	if (target.StartsWith("owned:")) {
		Item owned;
		if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(ulong.Parse(target.Substring(6)), out owned) || !cam.body.HoldingItem(owned))
			return "{\"ok\":false,\"error\":\"missing-owner-item\"}";
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, item = idOf(owned), favourite = owned.favourited, swatch = owned.colorSwatch });
	}
	var view = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
	var focus = view.GetProperty("FocusedSteamId", stat).GetValue(null).ToString();
	var worn = new System.Collections.Generic.List<string>();
	foreach (var obj in cam.unwearButtons) if (obj != null && obj.activeInHierarchy) worn.Add(idOf(obj.GetComponent<InvButton>().refItem));
	var p = new UnityEngine.Vector2(-1, -1);
	var hits = UIUtil.GetEventSystemRaycastResults(null);
	var hit = false;
	Item aimed = null;
	if (target == "trader") {
		foreach (var ray in hits) {
			if (ray.gameObject.GetComponent<InvButton>() != null) break;
			if (ray.gameObject.CompareTag("TradeThing")) { hit = true; break; }
		}
		foreach (var obj in UnityEngine.GameObject.FindGameObjectsWithTag("TradeThing")) {
			var rect = obj.GetComponent<UnityEngine.RectTransform>();
			if (rect == null) continue;
			var at = UnityEngine.RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
			foreach (var ray in UIUtil.GetEventSystemRaycastResults(at)) {
				if (ray.gameObject.GetComponent<InvButton>() != null) break;
				if (ray.gameObject == obj) { p = at; break; }
			}
			if (p.x > 0f) break;
		}
	} else if (target != "read") {
		var buttons = cam.containerMenu.activeInHierarchy ? cam.containerMenu.GetComponentsInChildren<InvButton>() : cam.radialMenu.GetComponentsInChildren<InvButton>();
		foreach (var button in buttons) {
			if (!button.isActiveAndEnabled) continue;
			var item = button.GetItem();
			if (target == "empty" ? (!button.isBody || item != null) : idOf(item) != target) continue;
			var rect = button.GetComponent<UnityEngine.RectTransform>();
			var at = UnityEngine.RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
			if (at.x <= 0 || at.y <= 0 || at.x >= UnityEngine.Screen.width || at.y >= UnityEngine.Screen.height) continue;
			p = at;
			aimed = item;
			foreach (var ray in hits) {
				if (ray.gameObject.GetComponent<ItemLabel>() != null || ray.gameObject.CompareTag("TradeThing")) break;
				var first = ray.gameObject.GetComponent<InvButton>();
				if (first == null || !first.Overlaps(hits)) continue;
				hit = first == button;
				break;
			}
			break;
		}
	}
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	var deny = cam.uiSounds[(int)PlayerCamera.UISoundType.Deny].name;
	var denials = (int)recorder.GetMethod("CountAt", stat).Invoke(null, new object[] { deny, UnityEngine.Vector2.zero });
	var cue = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IDragUseCueState)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IDragUseCueState;
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = UnityEngine.Time.frameCount, hit, x = p.x, y = p.y, item = idOf(aimed), favourite = aimed != null && aimed.favourited,
		swatch = aimed == null ? -1 : aimed.colorSwatch, focus, worn, trade = cam.tradeMenu.activeSelf, panel = cam.containerMenu.activeInHierarchy, bag = idOf(cam.currentContainer), drag = idOf(cam.dragItem), denials,
		cue = cue != null && cue.Showing ? cue.Action.ToString() : "", recipient = cue == null ? "0" : cue.TargetSteamId.ToString(),
		credit = cam.currentTrader == null ? -1 : cam.currentTrader.totalValueGiven, value = aimed == null ? 0 : aimed.Stats.GetValue(aimed) });
}))()
