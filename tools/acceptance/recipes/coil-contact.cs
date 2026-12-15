// recipe: coil-contact
// args: mode=s instance=n sequence=s
// returns: ok, found, sequence, instance, cooldown, emitting, visible, clock, skin, afterFirst, afterSecond, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var instance = (int){{n:instance}};
	var sequence = {{s:sequence}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (mode == "cleanup" && PlayerCamera.main != null) PlayerCamera.main.isFreecam = false;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "stage") {
		var placed = Utils.Create("coil", body.transform.position + new Vector3(6f, 1f, 0f), 0f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, instance = placed.GetInstanceID() });
	}
	CoilScript target = null;
	var found = 0;
	foreach (var coil in UnityEngine.Object.FindObjectsOfType<CoilScript>(true)) {
		if (instance != 0 && coil.gameObject.GetInstanceID() != instance) continue;
		var stamp = coil.GetComponent<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>();
		if (stamp == null) continue;
		var id = stamp.CreatorSteamId + "/" + stamp.CreationSequence;
		if (sequence.Length > 0 && id != sequence) continue;
		sequence = id;
		found++;
		target = coil;
	}
	if (found != 1 || target == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found });
	var building = target.GetComponent<BuildingEntity>();
	if (mode == "away" || mode == "watch") {
		var centre = (Vector2)target.transform.position;
		ConsoleScript.instance.freecamPos = mode == "watch" ? centre : centre + Vector2.right * (centre.x > 0 ? -96f : 96f);
		PlayerCamera.main.isFreecam = true;
	}
	if (mode == "cleanup") {
		target.gameObject.AddComponent<CasualtiesUnknownOnline.GameAdapter.World.RemoteEntityDeath>();
		building.indestructible = false;
		building.health = 0f;
		return "{\"ok\":true}";
	}
	System.Func<float> sum = () => {
		float total = 0;
		foreach (var part in body.limbs) total += part.skinHealth;
		return total;
	};
	var skin = sum();
	var afterFirst = skin;
	if (mode == "shock") {
		target.Shock(body.limbs[11]);
		afterFirst = sum();
		target.Shock(body.limbs[11]);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found, sequence, skin, afterFirst, afterSecond = sum(),
		cooldown = target.cooldown, emitting = target.part.isEmitting, visible = target.GetComponent<Renderer>().isVisible,
		clock = Time.time, x = target.transform.position.x, y = target.transform.position.y });
}))()
