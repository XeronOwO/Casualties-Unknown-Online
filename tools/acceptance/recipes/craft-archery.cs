// recipe: craft-archery
// args: none
// serves: casualtiescraft-integration
// returns: ok, x, y, direction, guide, bows, shafts, error
// Read the live native sprites and world physics independently on each machine.
// Equip through item-provide and draw and release through stage-bind with the attack binding.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (body == null) return "{\"ok\":false,\"error\":\"missing-body\"}";
	var bows = new System.Collections.Generic.List<object>();
	var shafts = new System.Collections.Generic.List<object>();
	foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>()) {
		if (item == null || item.id == null) continue;
		var bow = item.id == "makeshiftbow" || item.id == "metalbow" || item.id == "titaniumbow";
		if (!bow && item.id != "arrow" && item.id != "plasticarrow" && item.id != "arrow_broken" && item.id != "plasticarrow_broken") continue;
		var owner = item.GetComponentInParent<Body>();
		var art = item.GetComponent<UnityEngine.SpriteRenderer>();
		var p = item.transform.position;
		var slot = item.GetComponentInParent<InventorySlot>();
		var holder = owner == null ? "world" : owner == body ? "local" : "peer";
		var id = item.GetComponent<CasualtiesUnknownOnline.Abstractions.IModItemIdentity>();
		var behaviour = item.GetComponent(bow ? "BowString" : "ArrowFlight") as UnityEngine.MonoBehaviour;
		var report = new { type=item.id, instance=id == null ? "" : id.Id.ToString(), holder,
			enabled=behaviour != null && behaviour.enabled, raised=owner != null && owner.armsAnimator.GetBool("gun"),
			inSlot=slot != null, selected=owner != null && owner.GetItem(owner.handSlot) == item,
			x=p.x, y=p.y, angle=item.transform.eulerAngles.z, speed=item.rb.velocity.magnitude,
			item.condition, physics=item.rb.bodyType.ToString(), simulated=item.rb.simulated,
			art=art == null || art.sprite == null ? "" : art.sprite.name, visible=art != null && art.enabled };
		if (bow) bows.Add(report); else shafts.Add(report);
	}
	var point = body.transform.position;
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true, x=point.x, y=point.y, direction=body.isRight,
		guide=camera.throwRenderer != null && camera.throwRenderer.enabled, bows, shafts});
}))()
