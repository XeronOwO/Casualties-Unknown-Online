// recipe: layer-motion
// args: mode=s
// Observe a layer transition (arm) or a jump (jump), then read the actual native movement.
((System.Func<string>)(() => {
	const string key = "CUO.acceptance.layer-motion";
	var domain = System.AppDomain.CurrentDomain;
	var camera = PlayerCamera.main;
	if (camera == null || !WorldGeneration.world) return "{\"ok\":false}";
	var frames = domain.GetData(key) as System.Collections.Generic.List<string>;
	var mode = {{s:mode}};
	if (mode == "arm" || mode == "jump") {
		frames = new System.Collections.Generic.List<string>();
		domain.SetData(key, frames);
		System.Collections.IEnumerator Track() {
			var start = Time.realtimeSinceStartup;
			var depth = WorldGeneration.world.biomeDepth;
			var moveAt = -1f;
			var last = "";
			var check = -1f;
			var mask = LayerMask.GetMask("Ground");
			while (camera && WorldGeneration.world && domain.GetData(key) == frames && frames.Count < 90 &&
				Time.realtimeSinceStartup - start < 75f && (moveAt < 0 || Time.realtimeSinceStartup - moveAt < 7f)) {
				var world = WorldGeneration.world;
				var b = camera.body;
				if (b && b.rb) {
					var now = Time.realtimeSinceStartup;
					var pos = (Vector2)b.transform.position;
					var flags = world.biomeDepth + (world.generatingWorld ? "g" : "_") +
						(b.grounded ? "f" : "_") + (b.rb.simulated ? "s" : "_") + (int)b.rb.constraints;
					if (moveAt < 0 && (mode == "jump" ? !b.grounded : world.biomeDepth != depth && !world.generatingWorld)) moveAt = now;
					if (last != flags || (moveAt >= 0 && now > check) || (world.generatingWorld && now > check)) {
						var vel = b.rb.velocity;
						var hit = Physics2D.OverlapBox(pos, new Vector2(1.55f,4.15f), 0f, mask);
						frames.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
							"{0:F2} {1} {2:F2},{3:F2} {4:F2},{5:F2} {6}",now-start,flags,pos.x,pos.y,vel.x,vel.y,hit ? hit.name : "-"));
						last = flags;
						check = now + (moveAt < 0 ? 0.5f : 0.135f);
					}
				}
				yield return null;
			}
		}
		camera.StartCoroutine(Track());
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = frames != null, jumpKey = KeyBinds.GetBind("jump").ToString(), frames });
}))()
