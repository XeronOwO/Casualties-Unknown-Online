// recipe: medical-station
// args: mode=s x=n y=n guest=s
// serves: medical-station
// returns: ok, ready, spent, beam, hunger, skin, bleed, remoteBleed, remoteSkin, x, y, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var position = new Vector2((float)({{n:x}}), (float)({{n:y}}));
	var body = PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "origin") return System.Text.Json.JsonSerializer.Serialize(new { ok = body.rb.simulated, x = body.rb.position.x, y = body.rb.position.y });
	if (mode == "release") {
		body.transform.position = position;
		body.rb.position = position;
		body.rb.simulated = true;
		body.SetVelocity(Vector2.zero);
		Physics2D.SyncTransforms();
		return "{\"ok\":true}";
	}
	if (mode == "stage") {
		var prefab = Resources.Load<GameObject>("medicalstation");
		if (prefab == null || prefab.GetComponent<MedStationScript>() == null) return "{\"ok\":false,\"error\":\"missing-medical-station\"}";
		Utils.Create("medicalstation", position, 0f);
		return "{\"ok\":true}";
	}
	MedStationScript station = null;
	foreach (var candidate in UnityEngine.Object.FindObjectsOfType<MedStationScript>(true)) {
		if (((Vector2)candidate.transform.position - position).sqrMagnitude < 0.001f) { station = candidate; break; }
	}
	if (station == null || station.build == null) return "{\"ok\":true,\"ready\":false}";
	if (mode == "patient" || mode == "witness") {
		body.rb.simulated = false;
		body.transform.position = position + Vector2.right * (mode == "patient" ? 0f : 1.25f);
		body.rb.position = body.transform.position;
		body.SetVelocity(Vector2.zero);
		body.hunger = 60f;
		body.limbs[4].skinHealth = 50f;
		if (mode == "patient") body.limbs[4].bleedAmount = 18f;
	}
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	if (mode == "touch") typeof(MedStationScript).GetMethod("OnTriggerEnter2D", flags).Invoke(station, new object[] { body.GetComponent<BoxCollider2D>() });
	var spent = (bool)typeof(MedStationScript).GetField("didHeal", flags).GetValue(station);
	var remoteBleed = -1f;
	var remoteSkin = -1f;
	var guest = ulong.Parse({{s:guest}});
	if (guest != 0) {
		var store = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore));
		var data = store.GetSavedCharacter(guest);
		var limb = data == null ? null : data.Limbs.Find(l => l.Index == 4);
		if (limb != null) { remoteBleed = limb.BleedAmount; remoteSkin = limb.SkinHealth; }
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = true, spent, beam = station.GetComponent<LineRenderer>().enabled,
		hunger = body.hunger, skin = body.limbs[4].skinHealth, bleed = body.limbs[4].bleedAmount, remoteBleed, remoteSkin });
}))()
