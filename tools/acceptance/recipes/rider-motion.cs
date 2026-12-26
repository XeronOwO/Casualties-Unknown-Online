// recipe: rider-motion
// args: mode=s
// serves: rider-sleep
// returns: ok, frames, asleep, awake, maxSleepTilt, maxWakeTilt
// Follow one rider from the start of the walk through the jump and wake transition.
((System.Func<string>)(() => {
	const string key = "CUO.acceptance.rider-motion";
	var mode = {{s:mode}};
	var domain = System.AppDomain.CurrentDomain;
	var samples = domain.GetData(key) as float[];
	var camera = PlayerCamera.main;
	if (mode == "local" || mode == "peer") {
		if (!camera || !camera.body) { return "{\"ok\":false}"; }
		var target = camera.body;
		if (mode == "peer") {
			var driver = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
				.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
			target = System.Array.Find(UnityEngine.Object.FindObjectsOfType<Body>(), body => body != camera.body && body.GetComponent(driver));
		}
		if (!target) { return "{\"ok\":false}"; }
		samples = new float[4];
		domain.SetData(key, samples);
		System.Collections.IEnumerator Track() {
			var start = Time.realtimeSinceStartup;
			while (target && domain.GetData(key) == samples && Time.realtimeSinceStartup - start < 45f) {
				var phase = target.sleeping ? 0 : 1;
				var tilt = Mathf.Abs(Mathf.DeltaAngle(0f, target.limbs[1].transform.eulerAngles.z));
				samples[phase]++;
				samples[phase + 2] = Mathf.Max(samples[phase + 2], tilt);
				yield return null;
			}
		}
		camera.StartCoroutine(Track());
	}
	else { domain.SetData(key, null); }
	if (samples == null) { return "{\"ok\":false}"; }
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, frames = samples[0] + samples[1],
		asleep = samples[0], awake = samples[1], maxSleepTilt = samples[2], maxWakeTilt = samples[3] });
}))()
