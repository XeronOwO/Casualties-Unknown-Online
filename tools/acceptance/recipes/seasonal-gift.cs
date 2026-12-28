// recipe: seasonal-gift
// args: action=s
// serves: two-member-seasonal-gifts
// returns: ok, holiday, ground, visible, target, frozen, clickable, held, hats, toys, variant, recorded, carried
//
// Count real ground instances and verify that rendering and hit tests select the same box.
// Only call the game's pickup and use actions on the local player's visible copy.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var body = PlayerCamera.main.body;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-body\"}"; }
	var holiday = SeasonalManager.GetSeasonalEvent() == SeasonalManager.SeasonalEventType.Holidays;
	var ground = 0;
	var visible = 0;
	var clickable = 0;
	var frozen = 0;
	var aligned = true;
	var same = true;
	var origin = UnityEngine.Vector3.zero;
	Item target = null;
	var id = "0";
	foreach (var item in Item.allItems) {
		if (item == null || item.id != "present" || item.transform.parent != null) { continue; }
		if (ground == 0) { origin = item.transform.position; }
		same &= (item.transform.position - origin).sqrMagnitude < 0.01f;
		ground++;
		if (item.GetComponent<ItemLock>() != null && item.rb.constraints == UnityEngine.RigidbodyConstraints2D.FreezeAll) { frozen++; }
		var draws = false;
		var hits = false;
		foreach (var r in item.GetComponentsInChildren<UnityEngine.Renderer>()) { draws |= r.enabled; }
		foreach (var hit in item.GetComponentsInChildren<UnityEngine.Collider2D>()) { hits |= hit.enabled; }
		if (draws) { visible++; }
		if (hits) { clickable++; }
		aligned &= draws == hits;
		if (draws && hits) {
			target = item;
			var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			id = marker == null ? "0" : marker.Id.ToString();
		}
	}
	if (action == "take") {
		var slot = body.FirstEmptySlot();
		if (target == null || visible != 1 || clickable != 1 || !slot.HasValue) { return "{\"ok\":false,\"error\":\"no-unique-pickup-or-slot\"}"; }
		body.PickUpItem(target, slot.Value);
		if (!body.HoldingItem(target)) { return "{\"ok\":false,\"error\":\"pickup-failed\"}"; }
	}
	var held = 0;
	var hats = 0;
	var toys = 0;
	var variant = -1;
	var recorded = -1;
	var carried = new System.Collections.Generic.List<string>();
	Item box = null;
	foreach (var item in body.GetAllItemsThorough()) {
		if (item == null) { continue; }
		var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (item.condition > 0f) { carried.Add(item.id + "/" + (identity == null ? "0" : identity.Id.ToString())); }
		if (item.id == "present" && item.condition > 0f) { box = item; held++; }
		if (item.id == "holidayhat") { hats++; }
		if (item.id == "plushie") {
			toys++;
			var plush = item.GetComponent<PlushScript>();
			if (plush != null && plush.index >= 0 && plush.index < plush.possibleSprites.Length && plush.selectedSound == plush.possibleSounds[plush.index] && item.GetComponent<UnityEngine.SpriteRenderer>().sprite == plush.possibleSprites[plush.index]) { variant = plush.index; }
			var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			if (marker != null) {
				var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
				var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
				var row = kernel.FindItem(marker.Id);
				if (row.HasValue) {
					foreach (var part in row.Value.Data.Components) {
						if (part.TypeName != "PlushScript") { continue; }
						foreach (var field in part.Fields) { if (field.Name == "index") { recorded = field.IntValue; } }
					}
				}
			}
		}
	}
	if (action == "open") {
		if (held != 1 || !body.HoldingItem(box)) { return "{\"ok\":false,\"error\":\"no-held-present\"}"; }
		body.UseItem(box);
	}
	carried.Sort(System.StringComparer.Ordinal);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, holiday, ground, visible, clickable, frozen, aligned, same, target = id, held, hats, toys, variant, recorded, carried = string.Join("|", carried.ToArray()) });
}))()
