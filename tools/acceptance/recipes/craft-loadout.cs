// recipe: craft-loadout
// args: none
// serves: craft-commands
// returns: ok, roots, mismatches
// Check both replicated placement and the children a player can actually open.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var rows = kernel.QueryItems();
	var roots = new System.Collections.Generic.List<object>();
	var mismatches = new System.Collections.Generic.List<string>();
	foreach (var row in rows.Values) {
		var name = row.Identity.DefinitionId;
		if (name != "largegravbag" && name != "bandolier" && name != "materialpouch" && name != "jetpack" &&
			name != "legpouch" && name != "batterypack" && name != "rechargebelt" && name != "traumarig") continue;
		var kind = row.Location.Kind.ToString();
		if ((kind != "Carried" && kind != "World") || row.Location.ParentItemId != 0) continue;
		var root = row.Identity.InstanceId;
		var id = root.ToString("X");
		var owner = kind == "World" ? "ground" : row.Location.Owner.Value == session.HostSteamId ? "host" : "guest";
		var children = new System.Collections.Generic.List<string>();
		foreach (var child in rows.Values) {
			if (child.Location.ParentItemId != root) continue;
			var cid = child.Identity.InstanceId.ToString("X");
			children.Add(cid + "/" + child.Identity.DefinitionId);
			if (child.Location.Kind.ToString() != (kind == "World" ? "World" : "Contained") ||
				child.Location.Owner.Value != row.Location.Owner.Value) mismatches.Add(id + "/" + cid + "/custody");
		}
		children.Sort(System.StringComparer.Ordinal);
		roots.Add(new { id, name, owner, children });
		if (kind != "World" && row.Location.Owner.Value != session.LocalSteamId) continue;
		Item item;
		if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(root, out item) || !item || item.id != name) {
			mismatches.Add(id + "/missing");
			continue;
		}
		var local = new System.Collections.Generic.List<string>();
		for (var i = 0; i < item.transform.childCount; i++) {
			var child = item.transform.GetChild(i).GetComponent<Item>();
			if (!child) continue;
			var tag = child.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			local.Add((tag == null ? "missing" : tag.Id.ToString("X")) + "/" + child.id);
		}
		local.Sort(System.StringComparer.Ordinal);
		if (!System.Linq.Enumerable.SequenceEqual(children, local)) mismatches.Add(id + "/children/" + children.Count + "/" + local.Count);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, roots, mismatches });
}))()
