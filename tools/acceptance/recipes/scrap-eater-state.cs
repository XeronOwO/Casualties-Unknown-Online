// recipe: scrap-eater-state
// args: x=n y=n payments=s
// serves: scrap-eater
// returns: ok, ready, amount, sibling, percent, gauge, terminal, present, machine, door, otherMachine, plays
((System.Func<string>)(() => {
	var pos = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
	var payments = {{s:payments}};
	var siblingPos = pos + new UnityEngine.Vector2(0.25f, 0f);
	var doorPos = pos + new UnityEngine.Vector2(0f, 1.5f);
	ScrapEaterScript eater = null, other = null;
	BuildingEntity door = null;
	var found = 0;
	foreach (var station in UnityEngine.Object.FindObjectsOfType<ScrapEaterScript>(true)) {
		if ((UnityEngine.Vector2)station.transform.position == pos) { eater = station; found++; }
		if ((UnityEngine.Vector2)station.transform.position == siblingPos) { other = station; found++; }
	}
	foreach (var building in UnityEngine.Object.FindObjectsOfType<BuildingEntity>(true)) {
		if (building.id == "reinforceddoor" && (UnityEngine.Vector2)building.transform.position == doorPos) { door = building; found++; }
	}
	if (found != 3 || eater == null || other == null || door == null || eater.build == null || other.build == null)
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = false, found, machine = eater != null, siblingFound = other != null, doorFound = door != null });
	var kernel = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var terminal = 0;
	var present = 0;
	foreach (var token in payments.Split(',')) {
		if (token.Length == 0) continue;
		var id = ulong.Parse(token);
		var row = kernel.FindItem(id);
		if (row.HasValue && row.Value.Identity.DefinitionId == "scrapmetal" && row.Value.Location.Kind.ToString() == "Terminal") terminal++;
		Item scene;
		if (CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out scene)) present++;
	}
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var plays = (int)recorder.GetMethod("CountAt", flags).Invoke(null, new object[] { "beep", pos });
	var armed = (bool)recorder.GetProperty("Enabled", flags).GetValue(null, null);
	var states = new System.Collections.Generic.List<string>();
	foreach (var building in new BuildingEntity[] { eater.build, door, other.build }) {
		var colliders = building.GetComponents<UnityEngine.Collider2D>();
		var blocked = false;
		foreach (var collider in colliders) if (collider.enabled) blocked = true;
		var behind = building.GetComponent<UnityEngine.SpriteRenderer>().sortingOrder == -999;
		states.Add(behind && !blocked ? "open" : (!behind && blocked ? "closed" : "mixed"));
	}
	var percent = UnityEngine.Mathf.RoundToInt(eater.scrapAmount / ScrapEaterScript.target * 100f);
	var template = Locale.GetBuilding(eater.build.id + "dsc");
	var gauge = template.Contains("<>") && eater.build.description == template.Replace("<>", percent.ToString());
	return System.Text.Json.JsonSerializer.Serialize(new { ok = armed, ready = true, amount = eater.scrapAmount, sibling = other.scrapAmount,
		percent, gauge, description = eater.build.description, terminal, present, machine = states[0], door = states[1], otherMachine = states[2], plays });
}))()
