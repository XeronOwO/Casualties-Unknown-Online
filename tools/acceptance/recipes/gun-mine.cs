// recipe: gun-mine
// args: mode=s x=s y=s
// Stage identical stock mines. Only the member gets a native render callback.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var point = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
	var body = PlayerCamera.main.body;
	if (mode == "origin") {
		point = (Vector2)body.transform.position + new Vector2(11.125f, 5.25f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = point.x, y = point.y });
	}
	if (mode == "place") {
		var go = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("gunmine"), point, Quaternion.identity);
		go.AddComponent(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.SpawnReplayMarker"));
		go.GetComponent<GunmineScript>().enabled = false;
	}
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var mine = UnityEngine.Object.FindObjectsOfType<GunmineScript>(true).Single(c => ((Vector2)c.transform.position).Equals(point));
	var latch = typeof(GunmineScript).GetField("didReload", flags);
	if (mode == "place") latch.SetValue(mine, true);
	if (mode == "touch") {
		body.transform.position = point + Vector2.up * 0.5f;
		body.rb.position = point + Vector2.up * 0.5f;
		Physics2D.SyncTransforms();
		typeof(GunmineScript).GetMethod("OnWillRenderObject", flags).Invoke(mine, null);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, cooldown = mine.cooldown, reloaded = (bool)latch.GetValue(mine) });
}))()
