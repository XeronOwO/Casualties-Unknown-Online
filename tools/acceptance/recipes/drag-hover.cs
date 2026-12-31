// recipe: drag-hover
// args: mode=s id=s slot=n
// The pointer and binding are virtual. PlayerCamera reads the edges and builds the UI casts.
// All ownership results come from the native slots or the ground instance on each client.
((System.Func<string>)(() => {
	var pc = PlayerCamera.main;
	var cam = Camera.main;
	if (!pc || !pc.body || !cam) return "{\"ok\":false,\"error\":\"no-player\"}";
	var mode = {{s:mode}};
	var id = System.Convert.ToUInt64({{s:id}}, 16);
	var slot = (int){{n:slot}};
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.drag-hover";
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	var vi = System.Linq.Enumerable.First(System.Linq.Enumerable.Select(domain.GetAssemblies(),
		a => a.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput")), t => t != null);
	var view = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
	ulong Focus() => (ulong)view.GetProperty("FocusedSteamId", flags).GetValue(null);
	void InputCall(string action, params object[] args) => vi.GetMethod(action, flags).Invoke(null, args);
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var sync = (CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl));
	if (sync.RemotePlayers.Count < 1) return "{\"ok\":false,\"error\":\"missing-peer\"}";
	var peer = sync.RemotePlayers[0];
	var remote = new Vector3(peer.Position.X, peer.Position.Y, 0f);
	var self = pc.body.transform.position;
	var wheelRoot = GameObject.Find("CUO Teammate Wheel");
	var names = new System.Collections.Generic.List<TMPro.TextMeshProUGUI>();
	int selected = -1;
	if (wheelRoot) {
		foreach (var nameRow in wheelRoot.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
			if (!nameRow.transform.parent || nameRow.transform.parent.name != "CUO Wheel Name") continue;
			var marker = nameRow.transform.parent.Find("Target");
			if (marker && marker.GetComponent<UnityEngine.UI.Image>().enabled) selected = names.Count;
			names.Add(nameRow);
		}
	}
	var away = remote.x < self.x ? 1f : -1f;
	var binding = KeyBinds.GetBind("iteminteract");
	var empty = new Vector2(Screen.width * 0.72f, Screen.height * 0.72f);
	void Move(Vector2 p) => InputCall("MoveTo", p.x, p.y);
	var proxy = view.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
	ulong Id(Item candidate) {
		if (!candidate) return 0UL;
		var marker = candidate.GetComponent(proxy);
		if (marker) return (ulong)proxy.GetField("Id", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(marker);
		return candidate.TryGetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>(out var t) ? t.Id : 0UL;
	}
	bool Wheel() => GameObject.Find("CUO Teammate Wheel") != null;
	bool Cue() {
		var outline = pc.playerDragIndicator;
		return outline && outline.enabled && outline.color.a > 0f
			&& Vector2.Distance(outline.transform.position, pc.body.transform.position) > 0.01f;
	}
	CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out var item);
	if (mode == "drop" || mode == "far") {
		var p = new Vector2(self.x + away * (mode == "far" ? 11f : 2.25f), self.y + (mode == "far" ? -1f : 0.25f));
		var created = Utils.Create("bandage", p, 0f);
		if (!created) return "{\"ok\":false,\"error\":\"spawn\"}";
		// Keep the fixture under the pointer through the next input frame, including over a shaft.
		if (created.TryGetComponent<Rigidbody2D>(out var rb)) rb.constraints = RigidbodyConstraints2D.FreezeAll;
		domain.SetData(key + ".source", created.GetComponent<Item>());
	}
	if (id == 0 && mode == "source") {
		item = domain.GetData(key + ".source") as Item;
		id = Id(item);
	}
	var point = item && item.TryGetComponent<Collider2D>(out var collider) && collider.enabled
		? cam.WorldToScreenPoint(collider.bounds.center) : Vector3.zero;
	if (mode == "start") {
		var origin = item.GetComponent<Collider2D>().bounds.center;
		InputCall("AimAtWorld", origin.x, origin.y);
		InputCall("PressKey", binding);
	} else if (mode == "scroll" && names.Count > 1) {
		InputCall("ScrollWheel", 1f);
	} else if (mode == "switch" && names.Count == 2 && selected >= 0) {
		Move(names[1-selected].transform.position);
	} else if (mode == "take" && !pc.dragItem && pc.radialMenu.localScale.x > 0.95f) {
		foreach (var b in UnityEngine.Object.FindObjectsOfType<InvButton>()) {
			if (!b.isActiveAndEnabled || !b.itemImg || Id(b.GetItem()) != id) continue;
			var position = b.itemImg.transform.position;
			if (!System.Linq.Enumerable.Any(UIUtil.GetEventSystemRaycastResults(position), h => h.gameObject.GetComponent<InvButton>() == b)) continue;
			Move(position);
			InputCall("PressKey", binding);
			break;
		}
	} else if (mode == "limb") {
		foreach (var limb in UnityEngine.Object.FindObjectsOfType<WoundViewLimb>()) {
			if (limb.limb != slot || limb.woundview != WoundView.view) continue;
			var rect = limb.GetComponent<RectTransform>();
			var position = rect.TransformPoint(rect.rect.center);
			if (!System.Linq.Enumerable.Any(UIUtil.GetEventSystemRaycastResults(position), h => h.gameObject.GetComponent<WoundViewLimb>() == limb)) continue;
			Move(position);
			break;
		}
	} else if (mode == "centre") {
		Move(pc.radialCircle.transform.position);
	} else if (mode == "medical" || mode == "backpack") {
		var part = GameObject.Find(mode == "medical" ? "CUO Wheel Medical" : "CUO Wheel Backpack");
		if (part) {
			Move(part.transform.position);
			domain.SetData(key + ".hover", Time.unscaledTime);
		}
	} else if (mode == "release") {
		InputCall("ReleaseKey", binding);
	} else if (mode == "away") {
		Move(empty);
	} else if (mode == "self") {
		InputCall("AimAtWorld", self.x, self.y);
	} else if (mode == "visit" || mode == "cross") {
		var events = new System.Collections.Generic.List<string>();
		domain.SetData(key, events);
		System.Collections.IEnumerator Visit() {
			var started = Time.unscaledTime;
			bool shown = false;
			var anchors = (CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery));
			if (!anchors.TryGetRemoteBodyBounds(peer.SteamId, out var area)) {
				events.Add("no visible body");
				yield break;
			}
			// A simulated player can point at the rendered torso even when its network root
			// is outside the sprite. Stand still in screen space while the camera settles.
			Move(new Vector2(area.X, Screen.height - area.Y));
			while (pc && domain.GetData(key) == events && Time.unscaledTime - started < 1.5f) {
				yield return null;
				if (!shown && Cue()) {
					shown = true;
					events.Add("outline");
					if (mode == "cross") Move(empty);
				}
				if (Wheel()) {
					if (!events.Contains("wheel")) events.Add("wheel");
					if (Time.unscaledTime - started >= 0.85f) break;
				}
				if (shown && mode == "cross" && !Cue() && Time.unscaledTime - started > 0.32f) break;
			}
			events.Add("end");
		}
		pc.StartCoroutine(Visit());
	} else if (mode == "aim") {
		foreach (var b in UnityEngine.Object.FindObjectsOfType<InvButton>()) {
			if (b.slot != slot || !b.isBody || !b.isActiveAndEnabled || !b.itemImg) continue;
			var pos = b.itemImg.transform.position;
			var casts = UIUtil.GetEventSystemRaycastResults(pos);
			if (!System.Linq.Enumerable.Any(casts, hit => hit.gameObject.GetComponent<InvButton>() == b)) continue;
			Move(pos);
			break;
		}
	}
	var labelObject = GameObject.Find("CUO Drag Use Cue Label");
	var label = labelObject ? labelObject.GetComponent<TMPro.TextMeshProUGUI>() : null;
	var hits = UIUtil.GetEventSystemRaycastResults(Input.mousePosition);
	var limbHit = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.Select(hits, h => h.gameObject.GetComponent<WoundViewLimb>()), l => l != null);
	var ring = wheelRoot ? wheelRoot.transform.Find("Action ring") : null;
	var shape = ring ? ring.GetComponent<UnityEngine.UI.MaskableGraphic>() : null;
	var packDisabled = shape && (bool)shape.GetType().GetField("_packDisabled", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(shape);
	var pack = GameObject.Find("CUO Wheel Backpack");
	var medic = GameObject.Find("CUO Wheel Medical");
	var left = pack ? pack.GetComponent<RectTransform>().anchoredPosition.x : 0f;
	var right = medic ? medic.GetComponent<RectTransform>().anchoredPosition.x : 0f;
	var nameBox = GameObject.Find("CUO Wheel Name");
	var hint = GameObject.Find("CUO Wheel Scroll");
	var hintText = hint ? hint.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
	var scrollHint = hintText && !string.IsNullOrWhiteSpace(hintText.text) && !hintText.isTextTruncated;
	var nameAlpha = nameBox ? nameBox.GetComponent<UnityEngine.UI.Image>().color.a : 0f;
	var ringAlpha = shape ? (byte)shape.GetType().GetField("_opacity", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(shape) / 255f : 0f;
	float Opacity(RectTransform box) => box && box.TryGetComponent<UnityEngine.UI.Graphic>(out var graphic) ? graphic.color.a : 0f;
	var nativeName = GlobalDark.main ? Opacity(GlobalDark.main.hoverNameBackground) : 0f;
	var nativeDescription = GlobalDark.main ? Opacity(GlobalDark.main.hoverDescriptionBackground) : 0f;
	var nameLabel = nameBox ? nameBox.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
	var cast = -1;
	foreach (var hit in hits) {
		if (hit.gameObject.TryGetComponent<InvButton>(out var button) && button.Overlaps(hits)) {
			cast = button.slot;
			break;
		}
	}
	var owned = -1;
	var count = 0;
	for (var i = 0; i < pc.body.slots.Length; i++) {
		if (id != 0 && pc.body.HoldingItem(i) && Id(pc.body.GetItem(i)) == id) {
			owned = i;
			count++;
		}
	}
	var pointer = Input.mousePosition;
	var world = cam.ScreenToWorldPoint(pointer);
	var bodyAtPointer = Physics2D.OverlapPoint(world, LayerMask.GetMask("Body", "Limb"));
	var under = 0;
	var boundsQuery = (CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery));
	foreach (var player in sync.RemotePlayers) {
		if (!player.IsLocal && boundsQuery.TryGetRemoteBodyBounds(player.SteamId, out var box) &&
			pointer.x >= box.Left && pointer.x <= box.Right && Screen.height - pointer.y >= box.Top && Screen.height - pointer.y <= box.Bottom) under++;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		pointerX=pointer.x, pointerY=pointer.y, bodies=under, nativeHit=bodyAtPointer != null, selfX=world.x-self.x, selfY=world.y-self.y,
		ok=true, mode, id=id.ToString("X"), point.x, point.y, cast, owned, count, binding=binding.ToString(),
		ground=item && item.transform.parent == null, inReach=item && pc.body.DoPickupCheck(item, true),
		drag=Id(pc.dragItem).ToString("X"), focus=Focus().ToString(), peer=peer.SteamId.ToString(), cue=Cue(),
		wheel=Wheel(), packDisabled, left, right, scrollHint, nameAlpha, ringAlpha, nativeName, nativeDescription, hoveringFor=domain.GetData(key + ".hover") is float since ? Time.unscaledTime - since : 0f, rows=names.Count, selected, distinct=names.Count == 2 &&
			names[0].text.StartsWith("#", System.StringComparison.Ordinal) &&
			names[1].text.StartsWith("#", System.StringComparison.Ordinal) &&
			names[0].text != names[1].text &&
			!names[0].isTextTruncated && !names[1].isTextTruncated,
		named=nameLabel && !string.IsNullOrWhiteSpace(nameLabel.text) && !nameLabel.isTextTruncated,
		limb=limbHit ? limbHit.limb : -1, chart=pc.woundView.activeSelf, open=pc.radialOpen, scale=pc.radialMenu.localScale.x, free=pc.body.FirstEmptySlot() ?? -1,
		label=label ? label.text : "", truncated=label && label.isTextTruncated,
		nativeCue=pc.playerDragIndicator.enabled, events=domain.GetData(key) as System.Collections.Generic.List<string>
	});
}))()
