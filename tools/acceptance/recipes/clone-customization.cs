// recipe: clone-customization
// args: none
// serves: 1.0-item-customization-truth
// returns: ok, count, items (id, label, swatch per rendered clone item), owners (cached connection IDs)
//
// The remote side of the customization reading: every item the carried-inventory
// renderer drew as a display clone, with the label and colour the clone carries.
// The host sets an item's values; the guest's copy must show them here. The
// clone marker is internal to the adapter, so the type is resolved by name.
((System.Func<string>)(() => {
	var cloneType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteCloneRender, CasualtiesUnknownOnline.GameAdapter", false);
	if (cloneType == null) { return "{\"ok\":false,\"error\":\"no-clone-type\"}"; }
	var clones = UnityEngine.Object.FindObjectsOfType(cloneType, true);
	var rows = new System.Collections.Generic.List<string>();
	foreach (var clone in clones) {
		var item = ((UnityEngine.Component)clone).GetComponent(typeof(Item)) as Item;
		if (item == null) { continue; }
		rows.Add("{\"id\":\"" + item.id + "\",\"label\":\"" + (item.label ?? "") + "\",\"swatch\":" + item.colorSwatch + "}");
	}
	var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var bridge = cloneType.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge").GetProperty("Impl").GetValue(null, null);
	var owners = new System.Collections.Generic.List<string>();
	foreach (var field in bridge.GetType().GetFields(flags)) {
		if (field.FieldType.Name != "GameAdapterDomains") { continue; }
		var domains = field.GetValue(bridge);
		var table = field.FieldType.GetField("FactTable", flags).GetValue(domains);
		var facts = (System.Collections.IDictionary)table.GetType().GetProperty("CloneData", flags).GetValue(table, null);
		foreach (var id in facts.Keys) { owners.Add(id.ToString()); }
	}
	return "{\"ok\":true,\"count\":" + rows.Count + ",\"owners\":\"" + string.Join(",", owners) + "\",\"items\":[" + string.Join(",", rows) + "]}";
}))()

