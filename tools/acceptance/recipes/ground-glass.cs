// recipe: ground-glass
// args: mode=s key=s instance=n
// returns: ok, instance, sibling, key, found, recorded, skin, muscle, pieces, feet, condition, error
// Move just the named shard under the local player's collider. Let the next physics step resolve it.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var key = {{s:key}};
	var instance = (int){{n:instance}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"missing-body\"}";
	var a = body.limbs[11];
	var b = body.limbs[14];
	if (a.dismembered || b.dismembered) return "{\"ok\":false,\"error\":\"missing-feet\"}";
	if (mode == "stage") {
		var pos = body.transform.position + new Vector3(6f, 1.5f, 0f);
		var first = Utils.Create("glassshards", pos, 0f);
		var second = Utils.Create("glassshards", pos, 0f);
		first.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
		second.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
		return System.Text.Json.JsonSerializer.Serialize(new {ok = true, instance = first.GetInstanceID(), sibling = second.GetInstanceID(), id = first.GetComponent<BuildingEntity>().id});
	}
	if (mode == "boots" && body.GetWearableBySlotID("feet") == null) {
		body.WearWearable(Utils.Create("tacticalboots", body.transform.position, 0f).GetComponent<Item>());
	}
	if (mode == "bare" || mode == "prosthetic") {
		var worn = body.GetWearableBySlotID("feet");
		if (worn != null) body.DropWearable(worn);
		foreach (var part in new[] { a, b }) {
			part.prostheticInfo = mode == "bare" ? default(Limb.ProstheticInfo) : new Limb.ProstheticInfo {
				hasProsthetic = true, itemId = "peo", maxHoles = 20, appearancePath = "Sprites/peooverlay", r = 1f, g = 1f, b = 1f };
		}
	}
	var found = 0;
	var stamped = 0;
	GroundGlass shard = null;
	var all = UnityEngine.Object.FindObjectsOfType<GroundGlass>(true);
	foreach (var glass in all) {
		var marker = glass.GetComponent<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>();
		if (marker == null) continue;
		stamped++;
		if (instance != 0 && glass.gameObject.GetInstanceID() != instance) continue;
		var id = marker.Id + "/" + marker.CellX + "/" + marker.CellY + "/" + marker.CreatorSteamId + "/" + marker.CreationSequence;
		if (key.Length > 0 && key != id) continue;
		key = id;
		found++;
		shard = glass;
	}
	var registry = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.RuntimeEntityRegistry));
	var table = (System.Collections.IDictionary)registry.GetType().GetField("_entities", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(registry);
	var recorded = false;
	foreach (CasualtiesUnknownOnline.Runtime.Session.World.RuntimeEntityKey entry in table.Keys) {
		if (entry.Id + "/" + entry.X + "/" + entry.Y + "/" + entry.CreatorSteamId + "/" + entry.CreationSequence == key) recorded = true;
	}
	if (mode == "touch") {
		if (found != 1 || shard == null) return "{\"ok\":false,\"error\":\"no-exact-shard\"}";
		var rigid = shard.GetComponent<Rigidbody2D>();
		rigid.constraints = RigidbodyConstraints2D.FreezeAll;
		rigid.bodyType = RigidbodyType2D.Static;
		rigid.simulated = true;
		var foot = body.GetComponent<BoxCollider2D>().bounds;
		var surface = shard.GetComponent<Collider2D>().bounds;
		rigid.position += new Vector2(foot.center.x - surface.center.x, foot.min.y + 0.08f - surface.max.y);
		Physics2D.SyncTransforms();
		body.rb.WakeUp();
	}
	var boots = body.GetWearableBySlotID("feet");
	return System.Text.Json.JsonSerializer.Serialize(new {ok = true, found, key, recorded, total = all.Length, stamped,
		feet = boots == null ? "" : boots.id, condition = boots == null ? -1f : boots.condition, wearMultiplier = boots == null ? 0f : boots.Stats.wearableHitDurabilityLossMultiplier,
		prosthetic = a.prostheticInfo.hasProsthetic && b.prostheticInfo.hasProsthetic,
		skin = a.skinHealth + b.skinHealth, muscle = a.muscleHealth + b.muscleHealth, pieces = a.shrapnel + b.shrapnel,
		bodyY = body.transform.position.y, glassY = shard == null ? 0f : shard.transform.position.y });
}))()
