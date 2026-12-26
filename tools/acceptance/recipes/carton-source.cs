// recipe: carton-source
// args: mode=s x=n y=n
// returns: ok, x, y, price, source, error
// Seed a matching offer on the two existing traders. Only the guest buys.
// On the host, opening a native keypad crate produces one predictable loose carton.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main.body;
	var at = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
	if (mode == "crate") {
		foreach (var opener in UnityEngine.Object.FindObjectsOfType<Openable>()) {
			if (!opener.isKeypad) { continue; }
			if (opener.name != "dropcapsule(Clone)") { continue; }
			var crate = opener.GetComponent<BuildingEntity>();
			if (!crate || crate.indestructible || crate.health <= 0f) { continue; }
			// Use the generated crate where it stands. Skip the keypad puzzle and random loot.
			var pos = crate.transform.position;
			var name = crate.name;
			crate.itemsDropOnDestroy = new ItemDrop[0];
			crate.guaranteedDropAmount = 0;
			crate.alwaysDrop = new[] { new ItemDrop { id = "box", chance = 1f, conditionMin = 1f, conditionMax = 1f } };
			crate.health = 0f;
			return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = pos.x, y = pos.y, source = name });
		}
		return "{\"ok\":false,\"error\":\"no-airdrop\"}";
	}
	if (mode == "place") {
		body.transform.position = new UnityEngine.Vector3(at.x, at.y + 1f, 0f);
		body.rb.position = body.transform.position;
		body.rb.velocity = UnityEngine.Vector2.zero;
		UnityEngine.Physics2D.SyncTransforms();
		return "{\"ok\":true}";
	}
	if (mode == "locate") { at = body.transform.position; }
	TraderScript trader = null;
	var best = 6f;
	foreach (var candidate in UnityEngine.Object.FindObjectsOfType<TraderScript>()) {
		var distance = UnityEngine.Vector2.Distance(at, candidate.transform.position);
		if (candidate.hostile || distance >= best || candidate.items == null || candidate.items.Count == 0) { continue; }
		trader = candidate;
		best = distance;
	}
	if (!trader) { return "{\"ok\":false,\"error\":\"no-trader\"}"; }
	var p = trader.transform.position;
	if (mode == "locate") { return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = p.x, y = p.y }); }
	if (best > 0.1f) { return "{\"ok\":false,\"error\":\"different-trader\"}"; }
	var offer = new TraderItem { id = "box", value = Item.GetItem("box").value, preference = TraderScript.TraderItemPreference.Indifferent };
	trader.items[0] = offer;
	trader.valueGiven = 100;
	var price = trader.ItemPrice(offer);
	if (mode == "buy") {
		PlayerCamera.main.currentTrader = trader;
		trader.TryPurchase(offer);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, price });
}))()
