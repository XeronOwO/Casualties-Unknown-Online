// recipe: craft-structures
// args: mode=s type=s
// serves: casualtiescraft-integration
// returns: ok, count, rows, held, intelligence, useInt, canPlace, marks, acted, error
// Read each endpoint independently. Only touch the unique fixture in reach.
// Contact drops a native item onto the charge. The normal collision starts the fuse.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var type = {{s:type}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null || (type != "plasticexplosive" && type != "asepticoperatingtable_building" && type != "lime_note"))
		return "{\"ok\":false,\"error\":\"missing-body-or-unknown-fixture\"}";
	BuildingEntity target = null;
	var rows = new System.Collections.Generic.List<object>();
	foreach (var entity in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
		if (entity == null || entity.id != type) continue;
		var pos = entity.transform.position;
		var renderer = entity.GetComponent<UnityEngine.SpriteRenderer>();
		var box = entity.GetComponent<UnityEngine.BoxCollider2D>();
		var use = entity.GetComponent<UsableObject>();
		target = entity;
		rows.Add(new { x=pos.x, y=pos.y, hp=entity.health, layer=entity.gameObject.layer,
			art=renderer != null && renderer.sprite != null ? renderer.sprite.name : "",
			width=box == null ? 0f : box.size.x, height=box == null ? 0f : box.size.y,
			use=use == null ? "" : use.toggleString, facing=entity.transform.localScale.x,
			description=entity.description });
	}
	var acted = false;
	var useInt = body.skills.INT;
	if (rows.Count == 1 && UnityEngine.Vector2.Distance(body.transform.position, target.transform.position) < 10f) {
		if (mode == "contact" && type == "plasticexplosive") {
			var weight = Utils.Create("scrapmetal", (UnityEngine.Vector2)target.transform.position + UnityEngine.Vector2.up * 1.4f, 0f);
			var rigid = weight.GetComponent<UnityEngine.Rigidbody2D>();
			rigid.simulated = true;
			rigid.gravityScale = 1f;
			rigid.velocity = UnityEngine.Vector2.down * 4f;
			acted = true;
		}
		if ((mode == "use" || mode == "wrench-10") && target.GetComponent<UsableObject>() != null) {
			var before = body.skills.INT;
			try {
				if (mode == "wrench-10" && type == "plasticexplosive") body.skills.INT = 10;
				useInt = body.skills.INT;
				// The add-on is optional. Invoke its usual public interaction on this building only.
				foreach (var component in target.GetComponents<UnityEngine.MonoBehaviour>()) {
					if (component == null || component.GetType().Namespace != "CasualtiesCraft") continue;
					var onUse = component.GetType().GetMethod("OnUse", System.Type.EmptyTypes);
					if (onUse == null) continue;
					onUse.Invoke(component, null);
					acted = true;
					break;
				}
			} finally { body.skills.INT = before; }
		}
	}
	var hand = body.GetItem(body.handSlot);
	var marks = 0;
	foreach (var renderer in UnityEngine.Object.FindObjectsOfType<UnityEngine.SpriteRenderer>()) {
		if (renderer.gameObject.name.StartsWith("blastmark")) marks++;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, count=rows.Count, rows, held=hand == null ? "" : hand.id,
		intelligence=body.skills.INT, useInt, canPlace=body.canPlaceBlock, marks, acted });
}))()
