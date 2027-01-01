// recipe: crystal-mimic
// args: mode=s x=s y=s
// Two separate mounts in a single block. Only the first crystal also has a shy effect.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var point = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var field = typeof(CrystalBehaviour).GetField("effects", flags);
	if (mode == "stage") {
		var body = PlayerCamera.main.body;
		point = new Vector2(Mathf.Floor(body.transform.position.x) + 14.125f, Mathf.Floor(body.transform.position.y) + 2.25f);
		var prefab = UnityEngine.Resources.Load<GameObject>("crystalmedium");
		for (int i = 0; i < 2; i++) {
			var pos = point + Vector2.right * (i * 0.125f);
			var go = UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity);
			// The neighbour takes the layout-only path used by generation. The first
			// crystal also exercises the runtime creation snapshot.
			if (i == 1) go.AddComponent(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.SpawnReplayMarker"));
			var crystal = go.GetComponent<CrystalBehaviour>();
			var list = new System.Collections.Generic.List<CrystalEffect>();
			field.SetValue(crystal, list);
			foreach (var name in new string[] { "CrystalMimic", "CrystalShy" }) {
				if (i == 1 && name == "CrystalShy") continue;
				var effect = (CrystalEffect)System.Activator.CreateInstance(typeof(CrystalBehaviour).Assembly.GetType(name));
				effect.crystal = crystal;
				list.Add(effect);
				effect.Start();
			}
			crystal.CheckCurrentChunk(WorldGeneration.world.GetClosestChunkScript(pos));
		}
	}
	var other = point + Vector2.right * 0.125f;
	var sites = UnityEngine.Object.FindObjectsOfType<BuildingEntity>(true).Where(b => b.name == "crystalmedium(Clone)").ToArray();
	var copies = sites.Where(b => ((Vector2)b.transform.position).Equals(point)).ToArray();
	var adjacent = sites.Where(b => ((Vector2)b.transform.position).Equals(other)).ToArray();
	var target = copies.Length == 0 ? null : copies[0].GetComponent<CrystalBehaviour>();
	var neighbour = adjacent.Length == 0 ? null : adjacent[0].GetComponent<CrystalBehaviour>();
	var effects = target == null ? null : (System.Collections.Generic.List<CrystalEffect>)field.GetValue(target);
	var nearby = neighbour == null ? null : (System.Collections.Generic.List<CrystalEffect>)field.GetValue(neighbour);
	if (mode == "remove" && target != null) UnityEngine.Object.Destroy(target.gameObject);
	if (mode == "partial") effects.RemoveAll(e => e.GetType().Name == "CrystalShy");
	if (mode == "hit") target.BuildingHit(new AttackInfo());
	if (mode == "neighbour") neighbour.BuildingHit(new AttackInfo());
	var mimic = effects == null ? null : effects.Find(e => e.GetType().Name == "CrystalMimic");
	var sibling = nearby == null ? null : nearby.Find(e => e.GetType().Name == "CrystalMimic");
	var shy = effects == null ? null : effects.Find(e => e.GetType().Name == "CrystalShy");
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, x = point.x.ToString("R", inv), y = point.y.ToString("R", inv),
		id = target == null ? 0 : target.GetInstanceID(), neighbour = neighbour == null ? 0 : neighbour.GetInstanceID(),
		copies = copies.Length, siblings = adjacent.Length, effects = effects == null ? 0 : effects.Count,
		mimic = mimic != null, shy = shy != null, sibling = sibling != null,
		spent = mimic != null && (bool)mimic.GetType().GetField("activated", flags).GetValue(mimic),
		triggered = sibling != null && (bool)sibling.GetType().GetField("activated", flags).GetValue(sibling),
		enemies = UnityEngine.Object.FindObjectsOfType<CrystalEnemy>(true).Length,
		laughs = UnityEngine.Object.FindObjectsOfType<AudioSource>(true).Count(a => a.isPlaying && a.clip != null && a.clip.name == "observerlaugh")
	});
}))()
