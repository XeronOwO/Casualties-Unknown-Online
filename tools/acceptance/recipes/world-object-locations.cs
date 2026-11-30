// recipe: world-object-locations
// args: ids=s
// returns: ok, groups (up to 20 native positions and hierarchies per requested prefab ID)
// The census reports full counts. Bound the location sample to the driver's response limit.
((System.Func<string>)(() => {
	var ids = new System.Collections.Generic.HashSet<string>({{s:ids}}.Split('|'), System.StringComparer.Ordinal);
	var groups = new System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.List<object>>(System.StringComparer.Ordinal);
	foreach (var entity in UnityEngine.Object.FindObjectsByType<BuildingEntity>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) {
		var id = entity.id ?? "(null)";
		if (id.Length == 0) { id = "(empty)"; }
		if (!ids.Contains(id)) { continue; }
		System.Collections.Generic.List<object> list;
		if (!groups.TryGetValue(id, out list)) {
			list = new System.Collections.Generic.List<object>();
			groups.Add(id, list);
		}
		if (list.Count >= 20) { continue; }
		var transform = entity.transform;
		list.Add(new {
			x = System.Math.Round(transform.position.x, 2),
			y = System.Math.Round(transform.position.y, 2),
			name = entity.name,
			parent = transform.parent == null ? "" : transform.parent.name,
			active = entity.gameObject.activeInHierarchy,
		});
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, groups });
}))()
