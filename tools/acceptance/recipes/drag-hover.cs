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
	if (sync.RemotePlayers.Count != 1) return "{\"ok\":false,\"error\":\"missing-peer\"}";
	var peer = sync.RemotePlayers[0];
	var remote = new Vector3(peer.Position.X, peer.Position.Y, 0f);
	var self = pc.body.transform.position;
	var away = remote.x < self.x ? 1f : -1f;
	var binding = KeyBinds.GetBind("iteminteract");
	var empty = new Vector2(Screen.width * 0.72f, Screen.height * 0.72f);
	void Move(Vector2 p) => InputCall("MoveTo", p.x, p.y);
	ulong Id(Item candidate) => candidate && candidate.TryGetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>(out var t) ? t.Id : 0UL;
	bool Cue() {
		var outline = pc.playerDragIndicator;
		return outline && outline.enabled && outline.color.a > 0f
			&& Vector2.Distance(outline.transform.position, remote) < Vector2.Distance(outline.transform.position, self);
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
			InputCall("AimAtWorld", remote.x, remote.y);
			while (pc && domain.GetData(key) == events && Time.unscaledTime - started < 1.5f) {
				yield return null;
				if (!shown && Cue()) {
					shown = true;
					events.Add("outline");
					if (mode == "cross") Move(empty);
				}
				if (pc.radialOpen) {
					events.Add("open");
					break;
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
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok=true, mode, id=id.ToString("X"), point.x, point.y, cast, owned, count, binding=binding.ToString(),
		ground=item && item.transform.parent == null, inReach=item && pc.body.DoPickupCheck(item, true),
		drag=Id(pc.dragItem).ToString("X"), focus=Focus().ToString(), peer=peer.SteamId.ToString(), cue=Cue(),
		open=pc.radialOpen, scale=pc.radialMenu.localScale.x, free=pc.body.FirstEmptySlot() ?? -1,
		label=label ? label.text : "", truncated=label && label.isTextTruncated,
		nativeCue=pc.playerDragIndicator.enabled, events=domain.GetData(key) as System.Collections.Generic.List<string>
	});
}))()
