// recipe: trader-use
// args: mode=s
// serves: the trader row's entry — opening the trade screen through the same call the game's own interact
//         path ends in (TraderScript.OnUse), on the nearest trader that stocks something
// returns: ok, count, menuOpen, menuBefore, name, x, y, distance, itemCount, cheapestIndex, cheapestPrice, valueGiven, detail
//
// The interact key is a pointer path: the game routes it through HandleDragging -> the object under the
// cursor -> the object's own use call, and this row measured that path failing at a trader standing three
// units away with the pointer aimed at its transform (menuOpen stayed false for five seconds). The call
// below is the one that path ends in, so the screen and everything after it are still the game's own; the
// pointer half is recorded as the row's residual in the ticket rather than pretended to work.
((System.Func<string>)(() => {
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var mode = {{s:mode}};
	var alternate = mode == "place-alt";
	if (mode == "census") {
		var count = UnityEngine.Object.FindObjectsOfType<TraderScript>(true).Length;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, count });
	}
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	var all = UnityEngine.Object.FindObjectsOfType(typeof(TraderScript));
	TraderScript nearest = null;
	var best = -1.0f;
	for (var i = 0; i < all.Length; i++) {
		var candidate = all[i] as TraderScript;
		if (candidate == null || candidate.hostile || candidate.items == null || candidate.items.Count == 0) { continue; }
		var build = candidate.GetComponent<BuildingEntity>();
		if (build == null || build.health <= 200f) { continue; }
		var far = UnityEngine.Vector2.Distance(candidate.transform.position, body.transform.position);
		if (nearest == null || far < best) { nearest = candidate; best = far; }
	}
	if (nearest == null) { return "{\"ok\":false,\"error\":\"no-trader\"}"; }
	var ground = UnityEngine.LayerMask.GetMask("Ground");
	var origin = (UnityEngine.Vector2)nearest.transform.position;
	var from = (UnityEngine.Vector2)body.transform.position;
	var foot = UnityEngine.Physics2D.Linecast(from, origin, ground);
	var clear = !foot || UnityEngine.Physics2D.OverlapPoint(origin, ground) != null;
	if (mode == "place" || alternate) {
		if (!alternate && best < 5f && clear && body.grounded && body.rb.velocity.sqrMagnitude < 0.25f) {
			return "{\"ok\":true,\"distance\":" + best.ToString(inv) + ",\"moved\":false}";
		}
		// Leave room for the second player and check the whole standing collider. A clear point alone
		// can put the feet inside a ledge and push the player past the native six-unit limit.
		var bounds = body.col.bounds;
		if (bounds.size.y <= 0f) { return "{\"ok\":false,\"error\":\"no-standing-collider\"}"; }
		var offset = (UnityEngine.Vector2)bounds.center - from;
		var offsets = alternate
			? new[] { -1.5f, -2.5f, -3.5f, 1.5f, 2.5f, 3.5f, 4.5f, -4.5f }
			: new[] { -2.5f, -3.5f, -1.5f, 2.5f, 1.5f, 3.5f, -4.5f, 4.5f };
		var heights = new[] { 2f, 4f, 6f, 8f, 10f, 12f };
		TraderScript reachable = null;
		var reachableFromBody = float.MaxValue;
		var reachablePosition = UnityEngine.Vector2.zero;
		for (var i = 0; i < all.Length; i++) {
			var candidate = all[i] as TraderScript;
			if (candidate == null || candidate.hostile || candidate.items == null || candidate.items.Count == 0) { continue; }
			var build = candidate.GetComponent<BuildingEntity>();
			if (build == null || build.health <= 200f) { continue; }
			var candidateOrigin = (UnityEngine.Vector2)candidate.transform.position;
			var candidateFromBody = UnityEngine.Vector2.Distance(candidateOrigin, from);
			if (candidateFromBody >= reachableFromBody) { continue; }
			for (var j = 0; j < offsets.Length; j++) {
				for (var k = 0; k < heights.Length; k++) {
					var above = candidateOrigin + new UnityEngine.Vector2(offsets[j], heights[k]);
					var seat = UnityEngine.Physics2D.Raycast(above, UnityEngine.Vector2.down, 24f, ground);
					if (!seat || seat.distance <= 0f || seat.normal.y < 0.95f) { continue; }
					var center = seat.point + UnityEngine.Vector2.up * (bounds.extents.y + 0.05f);
					var position = center - offset;
					if (UnityEngine.Vector2.Distance(position, candidateOrigin) >= 5f
						|| UnityEngine.Physics2D.OverlapBox(center, bounds.size, 0f, ground) != null
						|| (UnityEngine.Physics2D.Linecast(position, candidateOrigin, ground) && UnityEngine.Physics2D.OverlapPoint(candidateOrigin, ground) == null)) { continue; }
					reachable = candidate;
					reachableFromBody = candidateFromBody;
					reachablePosition = position;
					break;
				}
				if (reachable == candidate) { break; }
			}
		}
		if (reachable != null) {
			nearest = reachable;
			origin = (UnityEngine.Vector2)nearest.transform.position;
			body.transform.position = new UnityEngine.Vector3(reachablePosition.x, reachablePosition.y, body.transform.position.z);
			body.rb.position = reachablePosition;
			body.rb.velocity = UnityEngine.Vector2.zero;
			UnityEngine.Physics2D.SyncTransforms();
			return "{\"ok\":true,\"x\":" + reachablePosition.x.ToString(inv) + ",\"y\":" + reachablePosition.y.ToString(inv)
				+ ",\"distance\":" + UnityEngine.Vector2.Distance(reachablePosition, origin).ToString(inv) + ",\"moved\":true}";
		}
		return "{\"ok\":false,\"error\":\"no-clear-standing-point\",\"distance\":" + best.ToString(inv) + "}";
	}
	if (best >= 6f || !clear) {
		return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "not-in-trade-reach", distance = best, clear,
			x = from.x, y = from.y, traderX = origin.x, traderY = origin.y, body.grounded, velocityY = body.rb.velocity.y });
	}
	var menuBefore = (PlayerCamera.main.tradeMenu != null && PlayerCamera.main.tradeMenu.activeSelf) ? "true" : "false";
	// The game opens its trade screen only when the camera already holds a trader
	// (PlayerCamera.ToggleTradeMenu returns while `currentTrader` is null), and the pointer path that sets that
	// field reads the native cursor, which this driver cannot move (measured: the drag path entered with
	// usable=false at a trader three units away). The field below is the one that path sets; everything after it
	// is the game's own.
	PlayerCamera.main.currentTrader = nearest;
	nearest.OnUse();
	var menuOpen = (PlayerCamera.main.tradeMenu != null && PlayerCamera.main.tradeMenu.activeSelf) ? "true" : "false";
	var cheapestIndex = -1;
	var cheapestPrice = -1;
	for (var p = 0; p < nearest.items.Count; p++) {
		var priced = nearest.ItemPrice(nearest.items[p]);
		if (priced <= 0) { continue; }
		if (cheapestIndex < 0 || priced < cheapestPrice) { cheapestIndex = p; cheapestPrice = priced; }
	}
	return "{\"ok\":true,\"menuBefore\":" + menuBefore + ",\"menuOpen\":" + menuOpen
		+ ",\"name\":\"" + nearest.name.Replace("\"", "'") + "\""
		+ ",\"x\":" + nearest.transform.position.x.ToString("0.###", inv)
		+ ",\"y\":" + nearest.transform.position.y.ToString("0.###", inv)
		+ ",\"distance\":" + best.ToString("0.###", inv)
		+ ",\"itemCount\":" + nearest.items.Count.ToString(inv)
		+ ",\"cheapestIndex\":" + cheapestIndex.ToString(inv)
		+ ",\"cheapestPrice\":" + cheapestPrice.ToString(inv)
		+ ",\"valueGiven\":" + nearest.valueGiven.ToString(inv) + "}";
}))()

