// recipe: medical-shrapnel
// args: mode=s
// returns: ok, operation, running, ready, count, held, skinLoss, painGain, error
// Supply only the hit and the hand input. The native Update owns the grab, slip and removal.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var game = MinigameBase.main;
	var mini = game == null ? null : game.currentMinigame as ShrapnelMinigame;
	const System.Reflection.BindingFlags stat = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var handler = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteShrapnelOperationHandler", true);
	var session = handler.GetField("_activeShrapnel", stat).GetValue(null);
	var operation = session == null ? 0UL : (ulong)session.GetType().GetProperty("OperationId", inst).GetValue(session);
	var layout = session == null ? null : (System.Collections.ICollection)session.GetType().GetProperty("AuthoritativePieces", inst).GetValue(session);
	var self = mode == "self-lift" && session == null && mini != null;
	if (self) mode = "lift";
	var ready = self || (operation != 0 && mini != null && layout != null && layout.Count > 0);
	if (!ready) return System.Text.Json.JsonSerializer.Serialize(new { ok = mode == "read", operation, ready, running = mini != null });
	var fields = typeof(ShrapnelMinigame);
	var pieces = (System.Collections.Generic.List<UnityEngine.RectTransform>)fields.GetField("objects", inst).GetValue(mini);
	var held = fields.GetField("currentlyHeld", inst);
	var limb = (Limb)fields.GetField("limb", inst).GetValue(mini);
	var skin = limb.skinHealth;
	var pain = limb.pain;
	if (mode != "read") {
		var piece = pieces.Find(p => p != null && p.anchoredPosition.y < 35f);
		if (piece == null || held.GetValue(mini) != null) return "{\"ok\":false,\"error\":\"no-free-piece\"}";
		var start = game.handStartedClicking;
		var click = game.handClicking;
		var end = game.handStoppedClicking;
		var pos = game.handPos;
		var velocity = game.handVelocity;
		try {
			var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
			hits.Add(new UnityEngine.EventSystems.RaycastResult { gameObject = piece.gameObject });
			game.handStartedClicking = game.handClicking = true;
			game.handStoppedClicking = false;
			game.handPos = new UnityEngine.Vector2(piece.anchoredPosition.x, -100f);
			game.handVelocity = mode == "instant" ? UnityEngine.Vector2.up * 3f : UnityEngine.Vector2.zero;
			mini.Update(hits);
			hits.Clear();
			game.handStartedClicking = false;
			if (mode == "slip" || mode == "lift") {
				if (held.GetValue(mini) != piece) return "{\"ok\":false,\"error\":\"grab-missed\"}";
				game.handVelocity = UnityEngine.Vector2.up * (mode == "slip" ? 3f : 1f);
				if (mode == "lift") game.handPos += UnityEngine.Vector2.up * (40f - piece.anchoredPosition.y);
				mini.Update(hits);
				if (mode == "lift" && game.currentMinigame == mini) {
					game.handClicking = false;
					game.handStoppedClicking = true;
					mini.Update(hits);
				}
			}
		} finally {
			game.handStartedClicking = start;
			game.handClicking = click;
			game.handStoppedClicking = end;
			game.handPos = pos;
			game.handVelocity = velocity;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, operation, ready, running = game.currentMinigame == mini,
		count = pieces.FindAll(p => p != null && p.anchoredPosition.y < 35f).Count, held = held.GetValue(mini) != null,
		skinLoss = skin - limb.skinHealth, painGain = limb.pain - pain });
}))()
