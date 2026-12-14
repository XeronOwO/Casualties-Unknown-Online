// recipe: character-locks
// args: mode=s
// serves: character-choice, character-solo-lock
// returns: ok, staged, wonchar0, wonchar1, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
		|| string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT")))
		return "{\"ok\":false,\"error\":\"isolated-launch-required\"}";
	var domain = System.AppDomain.CurrentDomain;
	const string slot = "CUO.Acceptance.CharacterLocks";
	var staged = domain.GetData(slot) as int?[];
	var read = new System.Func<string, int?>(key => UnityEngine.PlayerPrefs.HasKey(key) ? (int?)UnityEngine.PlayerPrefs.GetInt(key) : null);
	if (mode == "lock" && staged == null) {
		staged = new int?[] { read("wonchar0"), read("wonchar1") };
		domain.SetData(slot, staged);
	}
	if (staged != null) {
		for (int i = 0; i < staged.Length; i++) {
			var key = "wonchar" + i;
			var expected = mode == "restore" ? staged[i] : (int?)0;
			if (read(key) == expected) continue;
			if (expected.HasValue) UnityEngine.PlayerPrefs.SetInt(key, expected.Value);
			else UnityEngine.PlayerPrefs.DeleteKey(key);
			if (read(key) != expected) return "{\"ok\":false,\"error\":\"readback-failed\"}";
		}
		if (mode == "restore") domain.SetData(slot, null);
	}
	return Newtonsoft.Json.JsonConvert.SerializeObject(new { ok = true, staged = mode == "lock", wonchar0 = read("wonchar0"), wonchar1 = read("wonchar1") });
}))()
