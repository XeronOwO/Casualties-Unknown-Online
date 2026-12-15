// recipe: mounted-building
// args: mode=s key=s ids=s
// Compare generation addresses, never scene instance numbers or nearest neighbours.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var key = {{s:key}};
	var ids = {{s:ids}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var assembly = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var lookup = assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.BuildingEntityLookup");
	var address = lookup.GetMethod("StableAddress", flags);
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	System.Func<CasualtiesUnknownOnline.GameState.Domains.WorldEntities.EntityPosition, string> name = p => p.Placement.HasValue
		? p.PrefabId + "/" + p.Placement.Value.Item1.ToString("R", inv) + "/" + p.Placement.Value.Item2.ToString("R", inv) : "";
	var mounts = new System.Collections.Generic.List<string>();
	var instant = new System.Collections.Generic.List<string>();
	var locked = new System.Collections.Generic.List<string>();
	BuildingEntity target = null;
	foreach (var building in UnityEngine.Object.FindObjectsOfType<BuildingEntity>(true)) {
		if (building.health < 0.5f || building.indestructible || building.animal || string.IsNullOrEmpty(building.id)) continue;
		if (mode != "list" && !key.StartsWith(building.id + "/", System.StringComparison.Ordinal)) continue;
		var open = building.GetComponent<Openable>();
		if (open == null && (!building.requireGround || (mode == "list" && building.health <= 2) || building.GetComponent<CrystalBehaviour>() != null)) continue;
		var value = address.Invoke(null, new object[] { building });
		if (value == null) continue;
		var id = name((CasualtiesUnknownOnline.GameState.Domains.WorldEntities.EntityPosition)value);
		if (id.Length == 0) continue;
		if (mode == "list") {
			if (open != null && (building.guaranteedDropAmount > 0 || building.alwaysDrop.Length > 0)) {
				(open.instantOpen ? instant : locked).Add(id);
			} else if (open == null && building.GetComponentInChildren<GeyserScript>(true) == null) mounts.Add(id);
		} else if (id == key) {
			if (target != null) return "{\"ok\":false,\"error\":\"duplicate address\"}";
			target = building;
		}
	}
	if (mode == "list") {
		mounts.Sort(System.StringComparer.Ordinal);
		var choices = mounts.FindAll(s => s.StartsWith("glowplant/", System.StringComparison.Ordinal));
		choices.AddRange(mounts);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mounts = choices.GetRange(0, System.Math.Min(100, choices.Count)), instant, locked });
	}
	if (mode != "read" && target == null) return "{\"ok\":false,\"error\":\"missing target\"}";
	var drops = new System.Collections.Generic.List<string>();
	var before = target == null ? -1f : target.health;
	if (mode == "hide") target.gameObject.SetActive(false);
	if (mode == "damage") {
		target.health -= 1f;
		var bridge = assembly.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge").GetProperty("Impl", flags).GetValue(null);
		bridge.GetType().GetMethod("OnBuildingEntityDamaged").Invoke(bridge, new object[] { target, 1f, false, false, CasualtiesUnknownOnline.Runtime.Protocol.Messages.SawContact.None });
	}
	if (mode == "open") {
		var items = new System.Collections.Generic.HashSet<Item>(UnityEngine.Object.FindObjectsOfType<Item>(true));
		var open = target.GetComponent<Openable>();
		var wasInstant = open.instantOpen;
		try {
			open.instantOpen = true;
			open.OnUse();
		} finally { if (open != null) open.instantOpen = wasInstant; }
		foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>(true)) {
			if (items.Contains(item) || item.transform.parent != null) continue;
			var tag = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			drops.Add(tag == null ? "0" : tag.Id.ToString(inv));
		}
	}
	var facts = kernel.QueryWorldEntities();
	var opens = 0;
	var recorded = -1f;
	if (facts != null) {
		foreach (var row in facts.OpenedEntities) if (name(row.Position) == key) opens++;
		foreach (var row in facts.BuildingHealth) if (name(row.Position) == key) recorded = row.Health;
	}
	var found = 0;
	if (ids.Length > 0) {
		var expected = new System.Collections.Generic.HashSet<string>(ids.Split(','));
		foreach (var row in kernel.QueryItems().Values) if (expected.Contains(row.Identity.InstanceId.ToString(inv)) && row.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.World) found++;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, key, before, health = target == null ? -1f : target.health, active = target != null && target.gameObject.activeInHierarchy, recorded, opens, drops, found });
}))()
