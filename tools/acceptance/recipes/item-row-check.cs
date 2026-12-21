// recipe: item-row-check
// args: none
// Read-only. Compare in both directions, including inactive rows for diagnosis.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	if (kernel == null) return "{\"ok\":false,\"error\":\"no-kernel\"}";
	var rows = kernel.QueryItems();
	var found = new System.Collections.Generic.List<object>();
	var present = new System.Collections.Generic.HashSet<ulong>();
	var absent = new System.Collections.Generic.List<object>();
	var carried = new System.Collections.Generic.List<object>();
	var count = 0;
	foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>()) {
		var tag = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (tag == null || tag.Id == 0) continue;
		count++;
		present.Add(tag.Id);
		if (rows.ContainsKey(tag.Id)) continue;
		var pos = item.transform.position;
		found.Add(new { item.id, instance = tag.Id.ToString("X"), x = (int)pos.x, y = (int)pos.y,
			parent = item.transform.parent == null ? "-" : item.transform.parent.name, root = item.transform.root.name,
			onBody = item.GetComponentInParent<Body>() != null, scene = item.gameObject.scene.name });
	}
	foreach (var entry in rows) {
		var row = entry.Value;
		var hasObject = present.Contains(entry.Key);
		var holder = CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationChain.HolderOf(
			row, id => rows.TryGetValue(id, out var parent) ? parent : null);
		if (hasObject && holder == 0) continue;
		var item = new { instance = entry.Key.ToString("X"), kind = row.Location.Kind.ToString(),
			id = row.Identity.DefinitionId, slot = row.Data.SlotIndex, owner = holder.ToString(),
			parent = row.Location.ParentItemId.ToString("X"), hasObject };
		if (!hasObject) absent.Add(item);
		if (holder != 0) carried.Add(item);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, count, rows = rows.Count, missing = found.Count,
		objects = found, absent, carried, duplicates = count - present.Count });
}))()
