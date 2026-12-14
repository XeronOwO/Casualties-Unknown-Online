// recipe: medical-peo
// args: mode=s limb=n stock=s condition=n
// serves: medical-peo
// returns: ok, limb, muscle, holes, chart, stock, held, material, kind, condition, running, operation, patches, filled, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var index = (int){{n:limb}};
	var stock = ulong.Parse({{s:stock}});
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var body = camera.body;
	const System.Reflection.BindingFlags stat = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	const System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var view = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteMedicalView", true);
	var remote = view.GetProperty("DisplayBody", stat).GetValue(null) as Body;
	if (mode == "patient") {
		index = System.Array.FindIndex(body.limbs, part => part != null && (part.isArm || part.isLegLimb)
			&& !part.isHead && !part.isVital && !part.isAbdomen && !part.dismembered && !part.broken && !part.dislocated);
		if (index < 0) return "{\"ok\":false,\"error\":\"no-extremity\"}";
		var target = body.limbs[index];
		target.prostheticInfo = new Limb.ProstheticInfo { hasProsthetic = true, itemId = "peo", maxHoles = 20,
			forceChange = 0.25f, armorChange = 0.6f, destroyItem = "titaniumsheet", appearancePath = "Sprites/peooverlay",
			r = 0.361f, g = 0.729f, b = 0.729f };
		target.skinHealth = 100f;
		target.muscleHealth = 70f;
	}
	if (mode == "sheet") {
		var slot = body.handSlot;
		if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"hand-occupied\"}";
		var item = Utils.Create("titaniumsheet", body.transform.position, 0f).GetComponent<Item>();
		item.condition = (float){{n:condition}};
		body.PickUpItem(item, slot, true);
		var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (marker == null || !body.HoldingItem(item)) return "{\"ok\":false,\"error\":\"no-sheet\"}";
		stock = marker.Id;
	}
	var game = MinigameBase.main;
	var repair = game == null ? null : game.currentMinigame as ProsthesisRepairMinigame;
	var operation = 0UL;
	var patches = -1;
	var filled = 0;
	if (repair != null) {
		var sessions = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteOtherUseSessions", true);
		var session = sessions.GetMethod("RepairSession", stat).Invoke(null, new object[] { repair });
		if (session != null) operation = (ulong)session.GetType().GetProperty("OperationId", inst).GetValue(session);
		var tiles = (System.Collections.Generic.List<UnityEngine.RectTransform>)repair.GetType().GetField("patches", inst).GetValue(repair);
		var holes = (System.Collections.Generic.List<UnityEngine.RectTransform>)repair.GetType().GetField("holes", inst).GetValue(repair);
		patches = tiles.Count;
		if (mode == "patch" && operation != 0 && tiles.Count == 1 && holes.Count > 0) {
			var tile = tiles[0];
			var hole = holes[0];
			var before = holes.Count;
			var start = game.handStartedClicking;
			var click = game.handClicking;
			var end = game.handStoppedClicking;
			var pos = game.handPos;
			try {
				game.handStartedClicking = game.handClicking = true;
				game.handStoppedClicking = false;
				game.handPos = tile.anchoredPosition;
				var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
				hits.Add(new UnityEngine.EventSystems.RaycastResult { gameObject = tile.gameObject });
				repair.Update(hits);
				game.handStartedClicking = game.handClicking = false;
				game.handStoppedClicking = true;
				game.handPos = tile.anchoredPosition + (UnityEngine.Vector2)(tile.parent.InverseTransformPoint(hole.position) - tile.localPosition);
				hits.Clear();
				repair.Update(hits);
				filled = before - holes.Count;
			} finally {
				game.handStartedClicking = start;
				game.handClicking = click;
				game.handStoppedClicking = end;
				game.handPos = pos;
			}
		}
	}
	var subject = mode == "chart" ? remote : body;
	var partRead = subject == null || index < 0 || index >= subject.limbs.Length ? null : subject.limbs[index];
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var row = kernel.FindItem(stock);
	Item live = null;
	var held = stock != 0 && CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(stock, out live) && live != null && body.HoldingItem(live);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, limb = index, chart = remote != null,
		muscle = partRead == null ? -1f : partRead.muscleHealth, holes = partRead == null ? 0 : partRead.prostheticInfo.maxHoles,
		stock = stock.ToString(), held, material = held ? live.condition : -1f,
		kind = row.HasValue ? row.Value.Location.Kind.ToString() : "missing", condition = row.HasValue ? row.Value.Data.Condition : -1f,
		running = game != null && game.currentMinigame != null, operation = operation.ToString(), patches, filled });
}))()
