// recipe: item-provide
// args: type=s mode=s
// serves: guest-container-contents-ghost-drops-on-host, carried-inventory-registration-re-report,
//         remote-inventory-native-parity-rework (the fixture pass: a body has six slots, so a scene
//         that needs a free one takes an unwanted item out through the game's own drop)
// returns: ok, mode, type, found, already, instanceId, slot, picked, parent, onBody, dropped, error, detail
//
// Puts a scenario item into the local body through the game's own calls. mode=find
// reports what the body already carries (the starting-supply grant); mode=create
// reproduces the native grant (Utils.Create + Body.PickUpItem(force:true)) when the
// run's startingsupplies setting did not hand the item out; mode=pickup takes the
// nearest matching world item, or pickup-chip targets the scanner marker, both
// through the native pickup guards. mode=drop takes the
// body's own item of that type out again through Body.DropItem(item), which is the
// game's own drop and reports nothing CUO-side unless the carrier sees it. A created
// item enters AFTER the first registration report — the row-2 shape (an id added after
// the first report) — and the run's record states it as the declared setup substitution.
// No inner lambda captures a local: the evaluator's Mono REPL refuses that shape.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags instanceFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var type = {{s:type}};
	var mode = {{s:mode}};
	if (mode != "find" && mode != "create" && mode != "pickup" && mode != "pickup-chip" && mode != "drop" && mode != "slots") {
		return "{\"ok\":false,\"error\":\"bad-mode\",\"detail\":\"mode must be find, create, pickup, pickup-chip, drop or slots\"}";
	}
	var camera = PlayerCamera.main;
	var body = camera != null ? camera.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	if (mode == "slots") {
		// The grant's own gate, slot by slot: `create` takes the first slot where the slot exists, `canPickUp` is true and the body
		// is not holding it, and refuses when none qualifies — so the reading that explains a `no-free-slot` is this table, not a
		// guess about which state flips it.
		var table = new System.Text.StringBuilder();
		for (var i = 0; i < body.slots.Length; i++) {
			var slot = body.slots[i];
			if (i > 0) { table.Append(","); }
			table.Append("{\"slot\":").Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
			table.Append(",\"null\":").Append(slot == null ? "true" : "false");
			table.Append(",\"canPickUp\":").Append(slot != null && slot.canPickUp ? "true" : "false");
			table.Append(",\"holding\":").Append(body.HoldingItem(i) ? "true" : "false").Append("}");
		}
		return "{\"ok\":true,\"mode\":\"slots\",\"count\":" + body.slots.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
			+ ",\"slots\":[" + table.ToString() + "]}";
	}
	// Every item the body carries: the slot occupants, the worn items, and their nested descendants.
	var items = new System.Collections.Generic.List<Item>();
	for (var slot = 0; slot < body.slots.Length; slot++) {
		var occupant = body.GetItem(slot);
		if (occupant != null) { items.Add(occupant); }
	}
	for (var limb = 0; limb < body.limbs.Length; limb++) {
		var limbTransform = body.limbs[limb].transform;
		for (var child = 0; child < limbTransform.childCount; child++) {
			var worn = limbTransform.GetChild(child).GetComponent<Item>();
			if (worn != null) { items.Add(worn); }
		}
	}
	for (var i = 0; i < items.Count; i++) {
		var descendants = items[i].GetComponentsInChildren<Item>(true);
		for (var d = 0; d < descendants.Length; d++) {
			if (descendants[d] != items[i] && !items.Contains(descendants[d])) { items.Add(descendants[d]); }
		}
	}
	Item held = null;
	var already = false;
	if (mode == "find") {
		for (var i = 0; i < items.Count; i++) {
			if (items[i].id == type) { held = items[i]; break; }
		}
		if (held == null) { return "{\"ok\":true,\"mode\":\"" + mode + "\",\"type\":\"" + type + "\",\"found\":false}"; }
		already = true;
	}
	else if (mode == "drop") {
		for (var i = 0; i < items.Count; i++) {
			if (items[i].id == type) { held = items[i]; break; }
		}
		if (held == null) { return "{\"ok\":false,\"error\":\"not-carried\",\"detail\":\"the local body carries no " + type + "\"}"; }
		var dropSlot = -1;
		for (var i = 0; i < body.slots.Length; i++) {
			if (body.GetItem(i) == held) { dropSlot = i; break; }
		}
		body.DropItem(held);
		return "{\"ok\":true,\"mode\":\"drop\",\"type\":\"" + type + "\""
			+ ",\"slot\":" + dropSlot.ToString(System.Globalization.CultureInfo.InvariantCulture)
			+ ",\"dropped\":" + (body.HoldingItem(held) ? "false" : "true")
			+ ",\"onBody\":" + (held.GetComponentInParent<Body>() != null ? "true" : "false")
			+ ",\"already\":false}";
	}
	else {
		var targetSlot = -1;
		for (var i = 0; i < body.slots.Length; i++) {
			if (body.slots[i] != null && body.slots[i].canPickUp && !body.HoldingItem(i)) { targetSlot = i; break; }
		}
		if (targetSlot < 0) {
			// The refusal carries the slot table it judged: "every slot is occupied or unusable" names the verdict,
			// and the four rows that read it in a batch (give-container-sound, crafting-outcome, two-member-continue,
			// remote-backpack-refresh) each need to say WHICH slot answered what (measured 2026-11-28 23:41:39: the
			// bag create was refused with no table in the record).
			var why = new System.Text.StringBuilder();
			for (var i = 0; i < body.slots.Length; i++) {
				if (i > 0) { why.Append(","); }
				var slotLimb = body.slots[i] == null ? null : body.slots[i].limb;
				why.Append("{\"slot\":").Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
				why.Append(",\"null\":").Append(body.slots[i] == null ? "true" : "false");
				why.Append(",\"canPickUp\":").Append(body.slots[i] != null && body.slots[i].canPickUp ? "true" : "false");
				why.Append(",\"holding\":").Append(body.HoldingItem(i) ? "true" : "false");
				// A slot answers false through `body.conscious` or through its limb's whole force product
				// (muscle, breakage, splint, pain, oxygen, stroke, prosthetic, forceMult). The force is read
				// as the game computes it, so the next reading names the factor instead of guessing it.
				why.Append(",\"force\":").Append(slotLimb == null ? "null" : slotLimb.totalForce.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
				why.Append(",\"muscle\":").Append(slotLimb == null ? "null" : slotLimb.muscleHealth.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
				why.Append(",\"splinted\":").Append(slotLimb != null && slotLimb.splinted ? "true" : "false");
				why.Append(",\"broken\":").Append(slotLimb != null && slotLimb.broken ? "true" : "false");
				why.Append(",\"dislocated\":").Append(slotLimb != null && slotLimb.dislocated ? "true" : "false");
				why.Append(",\"dismembered\":").Append(slotLimb != null && slotLimb.dismembered ? "true" : "false");
				why.Append(",\"isHead\":").Append(slotLimb != null && slotLimb.isHead ? "true" : "false");
				// `Body.HoldingItem(int)` is `slots[slot].transform.childCount > 0` (Body.cs:1406) and `GetItem(int)`
				// returns that first child's Item or null — so a slot can read "held" while its child is not an
				// Item at all. This walk names the child, which is the only reading that separates "an item sits
				// here" from "something else was parented under every slot" (measured 2026-11-29 01:27: all six
				// slots answered holding true with force 1 on the host during remote-backpack-refresh; whether that
				// child is an Item is what this line now answers — reviewed 2026-11-29, the Item half was inferred,
				// not read, when the sharing ticket first wrote it up).
				var child = body.slots[i] == null ? null : body.slots[i].transform.childCount > 0 ? body.slots[i].transform.GetChild(0) : null;
				why.Append(",\"child\":\"").Append(child == null ? "" : child.name.Replace("\"", "")).Append("\"");
				why.Append(",\"childItem\":").Append(child != null && child.GetComponent<Item>() != null ? "true" : "false").Append("}");
			}
			// Which body this verdict is about, and where it hangs: `PlayerCamera.main.body` is not stable —
			// three patches swap it for a view body (medical view, spectator, wearables focus) and each is
			// restored on the way out, so a refusal from the *wrong* body is the first thing this names.
			// Measured 2026-11-29: the host's refusal carried `bandage(Clone)` items under its own slots and
			// the member's carried `conscious:false, bloodOxygen:5.99`, so the next batch must say whether the
			// body read was the player's own before the slots are blamed.
			// `bodyRoot` said `Experiment(Clone)` while the same row's own `body-items` read `filled 5`: the
			// clone and the player's body disagreed, which leaves two owners for that verdict — the camera was
			// pointed at a clone's body, or `PlayerCamera.main` itself became a clone's camera (a clone that
			// carries a `PlayerCamera` re-runs `PlayerCamera.main = this` in `Awake`, PlayerCamera.cs:797/801).
			// The camera's own name and root separate those two, so the next batch names the owner instead of
			// guessing between them.
			var cameraRoot = camera == null || camera.transform.root == null ? "" : camera.transform.root.name.Replace("\"", "");
			var bodyRoot = body.transform.root == null ? "" : body.transform.root.name.Replace("\"", "");
			return "{\"ok\":false,\"error\":\"no-free-slot\",\"detail\":\"every body slot is occupied or unusable\""
				+ ",\"bodyName\":\"" + (body == null ? "" : body.gameObject.name.Replace("\"", "")) + "\""
				+ ",\"bodyRoot\":\"" + bodyRoot + "\""
				+ ",\"bodyParent\":\"" + (body.transform.parent == null ? "" : body.transform.parent.name.Replace("\"", "")) + "\""
				+ ",\"cameraName\":\"" + (camera == null ? "" : camera.gameObject.name.Replace("\"", "")) + "\""
				+ ",\"cameraRoot\":\"" + cameraRoot + "\""
				+ ",\"cameraHoldsBody\":" + (camera != null && camera.body == body ? "true" : "false")
				+ ",\"bodyUnderCameraRoot\":" + (cameraRoot.Length > 0 && bodyRoot == cameraRoot ? "true" : "false")
				+ ",\"conscious\":" + (body.conscious ? "true" : "false")
				+ ",\"bloodOxygen\":" + body.bloodOxygen.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
				+ ",\"averagePain\":" + body.averagePain.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
				+ ",\"curAdrenaline\":" + body.curAdrenaline.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
				+ ",\"strokeAmount\":" + body.strokeAmount.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
				+ ",\"disfigured\":" + (body.disfigured ? "true" : "false")
				+ ",\"slots\":[" + why.ToString() + "]}";
		}
		var force = false;
		if (mode == "create") {
			var spawned = Utils.Create(type, body.transform.position, 0f);
			if (spawned == null) { return "{\"ok\":false,\"error\":\"create-failed\",\"detail\":\"Utils.Create returned nothing for " + type + "\"}"; }
			held = spawned.GetComponent<Item>();
			if (held == null) {
				UnityEngine.Object.Destroy(spawned);
				return "{\"ok\":false,\"error\":\"create-failed\",\"detail\":\"the created object is not an Item\"}";
			}
			force = true;
		}
		else {
			var target = mode == "pickup-chip"
				? typeof(WorldGeneration).GetField("chip", instanceFlags).GetValue(WorldGeneration.world) as UnityEngine.Transform
				: null;
			if (mode == "pickup-chip") {
				if (target == null) { return "{\"ok\":false,\"error\":\"no-scanner-target\"}"; }
				UnityEngine.Physics2D.SyncTransforms();
				var centre = target.GetComponent<UnityEngine.Collider2D>().bounds.center;
				var hit = UnityEngine.Physics2D.OverlapPoint(centre, UnityEngine.LayerMask.GetMask("Item"));
				if (hit == null || hit.transform != target) { return "{\"ok\":false,\"error\":\"site-pickup-obstructed\"}"; }
			}
			var found = UnityEngine.Object.FindObjectsOfType(typeof(Item));
			var best = 0f;
			for (var i = 0; i < found.Length; i++) {
				var candidate = found[i] as Item;
				if (candidate == null || candidate.id != type) { continue; }
				if (mode == "pickup-chip" && candidate.transform != target) { continue; }
				if (candidate.GetComponentInParent<Body>() != null) { continue; }
				var distance = UnityEngine.Vector2.Distance(candidate.transform.position, body.transform.position);
				if (held == null || distance < best) { held = candidate; best = distance; }
			}
			if (held == null) { return "{\"ok\":false,\"error\":\"no-world-item\",\"detail\":\"no world item of type " + type + " is in the scene\"}"; }
		}
		body.PickUpItem(held, targetSlot, force);
		if (!body.HoldingItem(held)) {
			return "{\"ok\":false,\"error\":\"pickup-refused\",\"detail\":\"PickUpItem left " + type + " outside slot "
				+ targetSlot.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"}";
		}
	}
	var heldSlot = -1;
	for (var i = 0; i < body.slots.Length; i++) {
		if (body.GetItem(i) == held) { heldSlot = i; break; }
	}
	var itemId = 0UL;
	var components = held.GetComponents<UnityEngine.Component>();
	for (var i = 0; i < components.Length; i++) {
		if (components[i] == null || components[i].GetType().Name != "ItemInstanceId") { continue; }
		var idField = components[i].GetType().GetField("Id", instanceFlags);
		if (idField != null) {
			itemId = System.Convert.ToUInt64(idField.GetValue(components[i]));
		}
		else {
			var idProperty = components[i].GetType().GetProperty("Id", instanceFlags);
			if (idProperty != null) { itemId = System.Convert.ToUInt64(idProperty.GetValue(components[i], null)); }
		}
		break;
	}
	var parent = held.transform.parent != null ? held.transform.parent.name : "";
	var onBody = held.GetComponentInParent<Body>() != null;
	var renderer = held.GetComponent<UnityEngine.SpriteRenderer>();
	var sprite = renderer == null ? null : renderer.sprite;
	var spriteName = sprite == null ? "" : sprite.name;
	return "{\"ok\":true,\"mode\":\"" + mode + "\",\"type\":\"" + type + "\""
		+ ",\"found\":true,\"already\":" + (already ? "true" : "false")
		+ ",\"instanceId\":\"" + itemId + "\""
		+ ",\"slot\":" + heldSlot.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"picked\":" + (onBody ? "true" : "false") + ",\"parent\":\"" + parent + "\""
		+ ",\"sprite\":" + System.Text.Json.JsonSerializer.Serialize(spriteName)
		+ ",\"onBody\":" + (onBody ? "true" : "false")
		+ ",\"condition\":" + held.condition.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "}";
}))()
