// recipe: building-rupture
// args: none
// Compare stock damage thresholds, checkpoint writes and live hits before and after rendering.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("WorldEventSync", flags).GetValue(domains);
	var project = sync.GetType().GetMethod("OnBuildingHealthProjected", flags);
	var body = PlayerCamera.main.body;
	var temp = body.temperature;
	var dirt = body.dirtyness;
	var velocity = body.rb.velocity;
	var start = (Vector2)body.transform.position + new Vector2(1.125f, 3.25f);
	var point = start + new Vector2(3.25f, 0f);
	var fluids = FluidManager.main;
	var results = new System.Collections.Generic.Dictionary<string, object>();
	System.Func<BuildingEntity, Vector2, CasualtiesUnknownOnline.Protocol.Wire.WireEntityPosition> mount = (entity, at) =>
		new CasualtiesUnknownOnline.Protocol.Wire.WireEntityPosition {
			X = Mathf.FloorToInt(at.x), Y = Mathf.FloorToInt(at.y), PrefabId = entity.id,
			Placement = new CasualtiesUnknownOnline.Protocol.Wire.WireVector2 { X = at.x, Y = at.y }
		};
	foreach (var mode in new [] { "edge", "projected", "hit" }) {
		// Previous clones remain in the scene until the end of the frame. Never reuse a mount.
		start += Vector2.left;
		point += Vector2.left;
		var cell = WorldGeneration.world.WorldToBlockPos(point);
		var previous = fluids.GetLiquid(cell.x, cell.y);
		var a = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("coldpuff"), start, Quaternion.identity);
		var b = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("pussack"), point, Quaternion.identity);
		try {
			var puff = a.GetComponent<ColdPuffScript>();
			var sack = b.GetComponent<PusSackScript>();
			var cold = a.GetComponent<BuildingEntity>();
			var pus = b.GetComponent<BuildingEntity>();
			var before = new [] { cold.health, pus.health };
			typeof(ColdPuffScript).GetMethod("Start", flags).Invoke(puff, null);
			typeof(PusSackScript).GetMethod("Start", flags).Invoke(sack, null);
			var broke = typeof(PusSackScript).GetField("broke", flags);
			fluids.SetLiquid(point, 0);
			Physics2D.SyncTransforms();
			var loss = mode == "edge" ? 0f : 1f;
			if (mode == "hit") {
				cold.health = 149f;
				pus.health = 139f;
			} else {
				var rows = new [] {
					new CasualtiesUnknownOnline.Runtime.Protocol.Messages.BuildingEntityHealthEntryMsg { X = start.x, Y = start.y, Health = 150f - loss, Target = mount(cold, start) },
					new CasualtiesUnknownOnline.Runtime.Protocol.Messages.BuildingEntityHealthEntryMsg { X = point.x, Y = point.y, Health = 140f - loss, Target = mount(pus, point) }
				};
				project.Invoke(sync, new object[] { rows });
				project.Invoke(sync, new object[] { rows });
			}
			var initial = (bool)broke.GetValue(sack);
			for (var i = 0; i < 2; i++) {
				typeof(ColdPuffScript).GetMethod("Update", flags).Invoke(puff, null);
				typeof(PusSackScript).GetMethod("OnWillRenderObject", flags).Invoke(sack, null);
			}
			var expected = mode != "edge";
			var correct = cold.health == 150f - loss && pus.health == 140f - loss && initial == expected
				&& puff.blown == expected && (bool)broke.GetValue(sack) == expected
				&& (!expected || (a.GetComponent<SpriteRenderer>().sprite == puff.openSprite
					&& b.GetComponent<SpriteRenderer>().sprite == sack.breakSprite && cold.description == Locale.GetBuilding("coldpuffdsc2")));
			results.Add(mode, new { correct, before, initial, cold = cold.health, pus = pus.health, temperature = body.temperature - temp,
				dirtyness = body.dirtyness - dirt, liquid = fluids.GetLiquid(cell.x, cell.y) });
		} finally {
			fluids.SetLiquid(point, previous);
			a.SetActive(false);
			b.SetActive(false);
			UnityEngine.Object.Destroy(a);
			UnityEngine.Object.Destroy(b);
			body.temperature = temp;
			body.dirtyness = dirt;
			body.rb.velocity = velocity;
		}
	}
	results.Add("ok", true);
	return System.Text.Json.JsonSerializer.Serialize(results);
}))()
