// recipe: crystal-burn
// args: mode=s x=s y=s
// Equip a stock crystal at the same mounted point on both clients, away from incidental contacts.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var point = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
	var body = PlayerCamera.main.body;
	if (mode == "origin") {
		point = new Vector2(Mathf.Floor(body.transform.position.x) + 14.125f, Mathf.Floor(body.transform.position.y) + 3.25f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = point.x, y = point.y });
	}
	var field = typeof(CrystalBehaviour).GetField("effects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
	if (mode == "place") {
		var go = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("crystalmedium"), point, Quaternion.identity);
		go.AddComponent(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.SpawnReplayMarker"));
		var crystal = go.GetComponent<CrystalBehaviour>();
		var effect = (CrystalEffect)System.Activator.CreateInstance(typeof(CrystalBehaviour).Assembly.GetType("CrystalBurning"));
		effect.crystal = crystal;
		field.SetValue(crystal, new System.Collections.Generic.List<CrystalEffect> { effect });
		effect.Start();
		crystal.build.health = 100f;
		crystal.CheckCurrentChunk(WorldGeneration.world.GetClosestChunkScript(point));
	}
	var target = UnityEngine.Object.FindObjectsOfType<CrystalBehaviour>(true).Single(c => ((Vector2)c.transform.position).Equals(point));
	if (mode == "touch") {
		var burning = ((System.Collections.Generic.List<CrystalEffect>)field.GetValue(target)).Single();
		burning.Touched(body.gameObject);
		burning.Touched(body.gameObject);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, health = target.build.health });
}))()
