// recipe: held-item-pose
// args: none
// returns: ok, items
// Compare the materialized transform with the slot and limb on this exact rig.
((System.Func<string>)(() => {
	var bodies = UnityEngine.Object.FindObjectsOfType<Body>();
	var local = PlayerCamera.main.body;
	var rows = new System.Collections.Generic.List<object>();
	foreach (var body in bodies) {
		if (body != local && !body.transform.root.name.StartsWith("Character_", System.StringComparison.Ordinal)) { continue; }
		foreach (var slot in body.slots) {
			if (!slot || !slot.isHand) { continue; }
			foreach (var item in slot.GetComponentsInChildren<Item>(true)) {
				if (!item || item.transform.parent != slot.transform) { continue; }
				var tr = item.transform;
				rows.Add(new { self = body == local, character = body.charType, id = item.id, slot = slot.slot, own = slot.limb.transform.root == body.transform.root,
					offset = (tr.position - slot.transform.position).magnitude, angle = tr.localEulerAngles.z, scale = tr.localScale.x * slot.limb.transform.localScale.x });
			}
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, items = rows });
}))()
