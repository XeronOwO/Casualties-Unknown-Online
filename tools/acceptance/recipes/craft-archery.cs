// recipe: craft-archery
// args: none
// serves: casualtiescraft-integration
// returns: ok, x, y, direction, guide, bows, shafts, injuries, error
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
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var shot = !bow && behaviour ? behaviour.GetType().GetField("_shot", flags).GetValue(behaviour) : null;
		var fired = shot != null && (ulong)shot.GetType().GetProperty("Owner", flags).GetValue(shot, null) != 0;
		var reported = !bow && behaviour && (bool)behaviour.GetType().GetField("_reported", flags).GetValue(behaviour);
		var tip = WorldGeneration.world.WorldToBlockPos((UnityEngine.Vector2)(p + item.transform.up));
		var nearby = new System.Collections.Generic.List<object>();
		if (!bow && item.rb.bodyType == UnityEngine.RigidbodyType2D.Static) {
			var cell = WorldGeneration.world.WorldToBlockPos((UnityEngine.Vector2)p);
			for (var dx=-1; dx<=1; dx++) for (var dy=-1; dy<=1; dy++) {
				var pos = new UnityEngine.Vector2Int(cell.x+dx,cell.y+dy);
				var row = WorldGeneration.world.GetBlockDamage(pos);
				if (row != null) nearby.Add(new {pos.x,pos.y,row.damage});
			}
		}
		var support = WorldGeneration.world.GetBlockDamage(tip);
		var report = new { type=item.id, instance=id == null ? "" : id.Id.ToString(), holder,
			tipX=tip.x, tipY=tip.y, block=(int)WorldGeneration.world.GetBlock(tip),
			damage=support == null ? 0f : support.damage, nearby,
			fired, reported, enabled=behaviour != null && behaviour.enabled, raised=owner != null && owner.armsAnimator.GetBool("gun"),
			inSlot=slot != null, selected=owner != null && owner.GetItem(owner.handSlot) == item,
			x=p.x, y=p.y, angle=item.transform.eulerAngles.z, speed=item.rb.velocity.magnitude,
			bodyX=item.rb.position.x, bodyY=item.rb.position.y, bodyAngle=item.rb.rotation,
			aligned=UnityEngine.Vector2.Distance((UnityEngine.Vector2)p,item.rb.position)<0.01f
				&& UnityEngine.Mathf.Abs(UnityEngine.Mathf.DeltaAngle(item.transform.eulerAngles.z,item.rb.rotation))<0.1f,
			item.condition, physics=item.rb.bodyType.ToString(), simulated=item.rb.simulated,
			art=art == null || art.sprite == null ? "" : art.sprite.name, visible=art != null && art.enabled };
		if (bow) bows.Add(report); else shafts.Add(report);
	}
	var point = body.transform.position;
	var injuries = new System.Collections.Generic.List<object>();
	for (var index = 0; index < body.limbs.Length; index++) {
		var limb = body.limbs[index];
		if (!limb || limb.shrapnel == 0) continue;
		injuries.Add(new { index, limb.shrapnel, limb.skinHealth, limb.bleedAmount });
	}
	var line = new System.Collections.Generic.List<object>();
	foreach (var hit in UnityEngine.Physics2D.RaycastAll((UnityEngine.Vector2)point+UnityEngine.Vector2.up, UnityEngine.Vector2.right, 14f, UnityEngine.LayerMask.GetMask("Ground","Descriptor"))) {
		var building = hit.collider.GetComponentInParent<BuildingEntity>();
		line.Add(new {x=hit.point.x,y=hit.point.y,kind=hit.collider.GetType().Name,id=building == null ? "" : building.id});
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true, x=point.x, y=point.y, direction=body.isRight, body.idleTime, line,
		guide=camera.throwRenderer != null && camera.throwRenderer.enabled, bows, shafts, injuries});
}))()
