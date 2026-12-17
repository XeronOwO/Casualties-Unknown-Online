// recipe: medical-peo
// args: mode=s limb=n stock=s condition=n
// serves: medical-peo
// returns: ok, limb, muscle, holes, chart, stock, held, material, kind, condition, running, operation, patches, filled, scale, missed, snapped, error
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
	var scale = camera.mainCanvas.scaleFactor;
	var missed = false;
	var snapped = false;
	if (repair != null) {
		var sessions = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteOtherUseSessions", true);
		var session = sessions.GetMethod("RepairSession", stat).Invoke(null, new object[] { repair });
		if (session != null) operation = (ulong)session.GetType().GetProperty("OperationId", inst).GetValue(session);
		var tiles = (System.Collections.Generic.List<UnityEngine.RectTransform>)repair.GetType().GetField("patches", inst).GetValue(repair);
		var holes = (System.Collections.Generic.List<UnityEngine.RectTransform>)repair.GetType().GetField("holes", inst).GetValue(repair);
		patches = tiles.Count;
		if ((mode == "patch-small" || mode == "patch-large") && operation != 0 && tiles.Count == 1 && holes.Count > 0) {
			var tile = tiles[0];
			var hole = holes[0];
			foreach (var other in holes) if (other.position.x > hole.position.x) hole = other;
			var oldScale = camera.mainCanvas.scaleFactor;
			var before = holes.Count;
			var start = game.handStartedClicking;
			var click = game.handClicking;
			var end = game.handStoppedClicking;
			var pos = game.handPos;
			try {
				camera.mainCanvas.scaleFactor = mode == "patch-small" ? 0.75f : 1.5f;
				scale = camera.mainCanvas.scaleFactor;
				game.handStartedClicking = game.handClicking = true;
				game.handStoppedClicking = false;
				game.handPos = tile.anchoredPosition;
				var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
				hits.Add(new UnityEngine.EventSystems.RaycastResult { gameObject = tile.gameObject });
				repair.Update(hits);
				game.handStartedClicking = false;
				hits.Clear();
				var closeHole = repair.GetType().GetField("closeHole", inst);
				System.Action<float> move = distance => {
					var point = hole.position + UnityEngine.Vector3.right * (distance * scale);
					game.handPos = tile.anchoredPosition + (UnityEngine.Vector2)(tile.parent.InverseTransformPoint(point) - tile.localPosition);
					repair.Update(hits);
				};
				move(31f);
				missed = closeHole.GetValue(repair) == null && holes.Count == before;
				// Native Update keeps scanning after a snap, from the position of each hole it reached.
				var pointAtRelease = hole.position + UnityEngine.Vector3.right * (29f * scale);
				UnityEngine.RectTransform expected = null;
				foreach (var candidate in holes) {
					if (UnityEngine.Vector2.Distance(pointAtRelease, candidate.position) >= 30f * scale) continue;
					expected = candidate;
					pointAtRelease = candidate.position;
				}
				move(29f);
				snapped = expected != null && closeHole.GetValue(repair) == expected && UnityEngine.Vector3.Distance(tile.position, expected.position) < 0.01f;
				game.handClicking = false;
				game.handStoppedClicking = true;
				repair.Update(hits);
				filled = before - holes.Count;
				snapped = snapped && !holes.Contains(expected);
			} finally {
				camera.mainCanvas.scaleFactor = oldScale;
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
		running = game != null && game.currentMinigame != null, operation = operation.ToString(), patches, filled, scale, missed, snapped });
}))()
