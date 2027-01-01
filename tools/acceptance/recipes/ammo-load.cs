// recipe: ammo-load
// args: mode=s weapon=s round=s
// serves: carried-ammunition
// returns: ok, target, source, count, loaded, pending, error
// Unity removes consumed ammunition at the end of the frame.
((System.Func<string>)(() => {
	var body = PlayerCamera.main.body;
	var mode = {{s:mode}};
	var weapon = {{s:weapon}};
	var ammo = {{s:round}};
	var count = 0;
	Item target = null;
	Item source = null;
	for (var i = 0; i < body.slots.Length; i++) {
		var t = body.GetItem(i);
		if (t == null) continue;
		if (t.id == weapon) target = t;
		if (t.id == ammo) { source = t; count++; }
	}
	if (target == null) return "{\"ok\":false,\"error\":\"no-target\"}";
	var id = target.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id.ToString();
	var sourceId = source == null ? "" : source.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id.ToString();
	if (mode == "load") {
		if (count != 1 || !body.CanCombine(target, source)) return "{\"ok\":false,\"error\":\"cannot-load\"}";
		body.CombineItems(target, source);
	}
	var gun = target.GetComponent<GunScript>();
	var loaded = gun != null ? gun.roundsInMag + (gun.roundInChamber == GunScript.RoundInChamber.Round ? 1 : 0)
		: target.GetComponent<AmmoScript>().rounds;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, target = id, source = sourceId, count, loaded,
		pending = mode == "load" && source != null && body.HoldingItem(source) });
}))()
