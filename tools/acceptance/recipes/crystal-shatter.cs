// recipe: crystal-shatter
// args: none
// Four short-lived buildings share the game's crystal sprite. No Start, generation, colliders or native loot.
((System.Func<string>)(() => {
	var source = UnityEngine.Resources.Load<GameObject>("BloodCrystal").GetComponent<SpriteRenderer>();
	var color = new Color(0.2f, 0.6f, 0.8f, 1f);
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags methods = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", fields).GetValue(adapter);
	var sync = domains.GetType().GetField("WorldEventSync", fields).GetValue(domains);
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	var results = new System.Collections.Generic.Dictionary<string, object>();
	var center = PlayerCamera.main.body.transform.position;
	var index = 0;
	recorder.GetMethod("Start", methods).Invoke(null, null);
	try {
		foreach (var mode in new [] { "native", "remote", "ordinary", "restored" }) {
			var at = new Vector2(center.x + 1.37f + index++, center.y + 5.27f);
			if (mode == "restored") {
				var lookup = adapter.GetType().Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.BuildingEntityLookup");
				var find = lookup.GetMethod("At", methods);
				for (var i = 0; i < 20 && find.Invoke(null, new object[] { at.x, at.y }) != null; i++) at.y += 5f;
				if (find.Invoke(null, new object[] { at.x, at.y }) != null) return "{\"ok\":false,\"error\":\"no-free-point\"}";
			}
			var obj = new GameObject("CUO crystal presentation probe");
			try {
				obj.transform.position = at;
				var sprite = obj.AddComponent<SpriteRenderer>();
				sprite.sprite = source.sprite;
				sprite.color = color;
				var entity = obj.AddComponent<BuildingEntity>();
				entity.health = 20f;
				entity.itemsDropOnDestroy = new ItemDrop[0];
				entity.alwaysDrop = new ItemDrop[0];
				entity.specialShatter = mode != "ordinary";
				if (mode == "restored") {
					var entry = new CasualtiesUnknownOnline.Runtime.Protocol.Messages.BuildingEntityHealthEntryMsg { X = at.x, Y = at.y, Health = 0f };
					sync.GetType().GetMethod("OnBuildingHealthProjected", fields).Invoke(sync, new object[] { new [] { entry } });
				} else {
					if (mode != "native") obj.AddComponent<CasualtiesUnknownOnline.GameAdapter.World.RemoteEntityDeath>();
					entity.health = 0f;
				}
				entity.CheckDamage();
				var standard = 0;
				var special = 0;
				var tinted = 0;
				foreach (var p in UnityEngine.Object.FindObjectsOfType<ParticleSystem>()) {
					if (Vector2.Distance(p.transform.position, at) > 0.01f) continue;
					if (p.name == "BuildingBreakParticle(Clone)") standard++;
					if (p.name != "CrystalBreakParticle(Clone)") continue;
					special++;
					if (p.shape.sprite == source.sprite && p.shape.texture == source.sprite.texture && p.main.startColor.color == color) tinted++;
				}
				var sounds = (int)recorder.GetMethod("CountAt", methods).Invoke(null, new object[] { "crystalshatter", at });
				results.Add(mode, new { destroyed = entity.health == 0f, standard, special, tinted, sounds });
			} finally {
				obj.SetActive(false);
				UnityEngine.Object.Destroy(obj);
			}
		}
	} finally { recorder.GetMethod("Stop", methods).Invoke(null, null); }
	results.Add("ok", true);
	return System.Text.Json.JsonSerializer.Serialize(results);
}))()
