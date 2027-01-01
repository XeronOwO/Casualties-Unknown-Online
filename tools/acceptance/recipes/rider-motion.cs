// recipe: rider-motion
// args: mode=s
// serves: rider-sleep, direct-body-carry
// returns: ok, frames, asleep, awake, maxSleepTilt, maxWakeTilt, exactFrames, maxOffsetError
// Follow one rider from the start of the walk through the jump and wake transition.
((System.Func<string>)(() => {
	const string key = "CUO.acceptance.rider-motion";
	var mode = {{s:mode}};
	var domain = System.AppDomain.CurrentDomain;
	var samples = domain.GetData(key) as float[];
	var camera = PlayerCamera.main;
	if (mode == "local" || mode == "peer" || mode == "rescue") {
		if (!camera || !camera.body) { return "{\"ok\":false}"; }
		var target = camera.body;
		if (mode != "local") {
			var driver = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
				.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
			target = System.Array.Find(UnityEngine.Object.FindObjectsOfType<Body>(), body => body != camera.body && body.GetComponent(driver));
		}
		if (!target) { return "{\"ok\":false}"; }
		var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
		var entities = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl))
			as CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl;
		var rider = mode == "rescue" && entities.RemotePlayers.Count == 1 ? entities.RemotePlayers[0] : null;
		samples = new float[6];
		domain.SetData(key, samples);
		System.Collections.IEnumerator Track() {
			var start = Time.realtimeSinceStartup;
			var end = new WaitForEndOfFrame();
			while (target && domain.GetData(key) == samples && Time.realtimeSinceStartup - start < 45f) {
				if (rider != null) {
					yield return end;
					if (!target || rider.Conscious || rider.LimbPoses == null || rider.LimbPoses.Count == 0) { continue; }
					samples[4]++;
					foreach (var pose in rider.LimbPoses) {
						var actual = target.limbs[pose.Index].transform.position - target.transform.position;
						var x = (pose.WorldPosition.X - rider.Position.X) * (rider.IsRight == target.isRight ? 1f : -1f);
						var y = pose.WorldPosition.Y - rider.Position.Y;
						samples[5] = Mathf.Max(samples[5], Vector2.Distance(actual, new Vector2(x, y)));
					}
					continue;
				}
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
		asleep = samples[0], awake = samples[1], maxSleepTilt = samples[2], maxWakeTilt = samples[3],
		exactFrames = samples[4], maxOffsetError = samples[5] });
}))()
