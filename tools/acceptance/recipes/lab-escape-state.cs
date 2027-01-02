// recipe: lab-escape-state
// args: mode=s
// returns: ok, fired, target, ray, escape, storyEscaping, phase, escapeClock, scientistShot, health, lights, pulse, music, focus, jump
//
// A safe shot uses the game's TurretScript.Shoot collision path and only fires
// when a clear ray's first relevant target is the native Scientist collider.
// Player bodies are ignored and damage values are zero, so the row observes the
// researcher hit without changing either player's health or the surroundings.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var lab = EndLabScript.instance;
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (lab == null || body == null || WorldGeneration.world == null || WorldGeneration.world.biomeDepth != 11) {
		return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-live-lab" });
	}

	var fired = false;
	var prepared = false;
	object healthBeforeFire = null;
	var target = "";
	var ray = "";
	if (mode == "prepare-surgery") {
		if (!lab.doingEscape) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "escape-not-started" });
		if (body.hasCargo) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "cargo-already-prepared" });
		body.EmbedCargo();
		prepared = body.hasCargo;
	}
	if (mode == "fire") {
		if (lab.doingEscape) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "escape-already-started" });
		var scientist = lab.scientistAnim;
		var collider = scientist == null ? null : scientist.GetComponent<UnityEngine.Collider2D>();
		if (collider == null || !collider.enabled) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "scientist-collider-unavailable" });
		var bounds = collider.bounds;
		var origins = new UnityEngine.Vector2[] {
			new UnityEngine.Vector2(bounds.max.x + 1f, bounds.center.y),
			new UnityEngine.Vector2(bounds.center.x, bounds.max.y + 1f),
			new UnityEngine.Vector2(bounds.min.x - 1f, bounds.center.y),
			new UnityEngine.Vector2(bounds.center.x, bounds.min.y - 1f)
		};
		var directions = new UnityEngine.Vector2[] { UnityEngine.Vector2.left, UnityEngine.Vector2.down, UnityEngine.Vector2.right, UnityEngine.Vector2.up };
		var names = new string[] { "right-to-left", "above-to-below", "left-to-right", "below-to-above" };
		var mask = UnityEngine.LayerMask.GetMask("Ground", "Body", "Limb", "Descriptor");
		var chosen = -1;
		for (var i = 0; i < origins.Length && chosen < 0; i++) {
			var hits = UnityEngine.Physics2D.RaycastAll(origins[i], directions[i], 200f, mask);
			System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
			foreach (var hit in hits) {
				if (hit.collider == null || hit.transform == null) continue;
				var gameObject = hit.transform.gameObject;
				if (gameObject.layer == 6) break;
				if (gameObject.CompareTag("Scientist")) { chosen = i; target = gameObject.tag; break; }
			}
		}
		if (chosen < 0) return System.Text.Json.JsonSerializer.Serialize(new {
			ok = false, error = "no-unblocked-scientist-ray", scientist = scientist.transform.position,
			boundsMin = bounds.min, boundsMax = bounds.max, layers = new[] { "Ground", "Body", "Limb", "Descriptor" }
		});
		ray = names[chosen] + " from " + origins[chosen].ToString("F3") + " dir " + directions[chosen].ToString("F3");
		var source = lab.turret != null ? lab.turret.transform : scientist.transform;
		healthBeforeFire = new {
			alive = body.alive, conscious = body.conscious, brainDying = body.brainDying,
			brainHealth = body.brainHealth, consciousness = body.consciousness,
			bloodVolume = body.bloodVolume, bloodPressure = body.bloodPressure,
			heartRate = body.heartRate, bloodOxygen = body.bloodOxygen
		};
		TurretScript.Shoot(new FireInfo {
			pos = origins[chosen], dir = directions[chosen], ignoreTrans = source,
			ignoreBody = true, doTinnitus = false, structureDamage = 0f, animalDamage = 0f
		});
		fired = true;
	}

	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var elapsedField = typeof(EndLabScript).GetField("timeSinceEscape", fields);
	var escapeClock = elapsedField == null ? -1f : System.Convert.ToSingle(elapsedField.GetValue(lab), System.Globalization.CultureInfo.InvariantCulture);
	var movingField = typeof(Body).GetField("movingAllowed", fields);
	var jumpCooldownField = typeof(Body).GetField("jumpCooldown", fields);
	var movingAllowed = movingField != null && (bool)movingField.GetValue(body);
	var jumpCooldown = jumpCooldownField == null ? -1f : System.Convert.ToSingle(jumpCooldownField.GetValue(body), System.Globalization.CultureInfo.InvariantCulture);
	var animator = lab.scientistAnim;
	var animatorState = animator.GetCurrentAnimatorStateInfo(0);
	var scientistShot = animatorState.IsName("ScientistShot")
		|| (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("ScientistShot"));
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = HarmonyLib.Traverse.Create(adapter).Field("_domains").GetValue();
	var story = HarmonyLib.Traverse.Create(domains).Field("Story").GetValue();
	var decision = HarmonyLib.Traverse.Create(story).Field("_decision").GetValue();
	var escapingProperty = decision == null ? null : decision.GetType().GetProperty("Escaping");
	var decisionEscaping = escapingProperty != null && (bool)escapingProperty.GetValue(decision);
	var phase = HarmonyLib.Traverse.Create(story).Field("_phase").GetValue()?.ToString() ?? "unknown";
	var lights = lab.lights.Where(light => light != null && light.GetComponent<UnityEngine.SpriteRenderer>() != null)
		.Select(light => light.GetComponent<UnityEngine.SpriteRenderer>().color).ToArray();
	var redLights = lights.Count(color => color.r > 0.19f && color.g < 0.02f && color.b < 0.02f);
	var blackLights = lights.Count(color => color.r < 0.02f && color.g < 0.02f && color.b < 0.02f);
	// A frozen red fixture passes a colour check. Sample a whole native cycle
	// after rendering, independently of the acceptance transport's poll rate.
	const string pulseKey = "CUO.acceptance.lab.alarm";
	var domain = System.AppDomain.CurrentDomain;
	if (mode == "pulse" && lab.doingEscape && lights.Length > 0) {
		var fixtures = lab.lights.Where(l => l).Select(l => l.GetComponent<SpriteRenderer>()).ToArray();
		var meter = new int[] { lab.GetInstanceID(), 0, 255, 0, 0, 0 };
		domain.SetData(pulseKey, meter);
		System.Collections.IEnumerator WatchAlarm() {
			var end = new WaitForEndOfFrame();
			var start = Time.time;
			while (Time.time - start < 3.2f) {
				yield return end;
				if (!lab || !lab.doingEscape || !fixtures[0]) yield break;
				var red = ((Color32)fixtures[0].color).r;
				meter[1]++;
				meter[2] = Mathf.Min(meter[2], red);
				meter[3] = Mathf.Max(meter[3], red);
				foreach (var fixture in fixtures) {
					if (fixture && ((Color32)fixture.color).r != red) {
						meter[4]++;
						break;
					}
				}
			}
			meter[5] = 1;
		}
		lab.StartCoroutine(WatchAlarm());
	}
	var sample = domain.GetData(pulseKey) as int[];
	if (sample == null || sample[0] != lab.GetInstanceID()) sample = new int[6];
	var songs = MusicManager.main.biomeMusic[11].songs;
	var music = MusicManager.main.GetComponents<UnityEngine.AudioSource>()
		.Where(source => source != null && source.clip != null && (source.clip == songs[1] || source.clip == songs[2]))
		.Select(source => new { clip = source.clip.name, playing = source.isPlaying, mixed = !source.isVirtual, priority = source.priority, volume = source.volume }).ToArray();
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, fired, prepared, cargo = body.hasCargo, target, ray, bodyId = body.GetInstanceID(), character = body.charType, escape = lab.doingEscape,
		healthBeforeFire,
		storyEscaping = decisionEscaping, phase, escapeClock, lab.doTimer, scientistShot,
		scientistStateHash = animatorState.fullPathHash, scientistAnimationTime = animatorState.normalizedTime,
		health = new {
			alive = body.alive, conscious = body.conscious, brainDying = body.brainDying,
			brainHealth = body.brainHealth, consciousness = body.consciousness,
			bloodVolume = body.bloodVolume, bloodPressure = body.bloodPressure,
			heartRate = body.heartRate, bloodOxygen = body.bloodOxygen
		},
		lights = new { total = lights.Length, red = redLights, black = blackLights },
		pulse = new { frames = sample[1], low = sample[2], high = sample[3], split = sample[4], done = sample[5] == 1 },
		music, focusedLevel = body.focusedLevel, horrifiedLevel = body.horrifiedLevel,
		adrenaline = body.adrenaline,
		jump = new {
			wantsJumpInput = camera.wantsJumpInput, currentClimbable = body.currentClimbable != null,
			grounded = body.grounded, standing = body.standing, movingAllowed,
			forceWalk = body.forceWalk, forceNoMovement = body.forceNoMovement,
			jumpCooldown, timeSinceGrounded = body.GetType().GetField("timeSinceGrounded", fields)?.GetValue(body),
			jumpSpeed = body.actualJumpSpeed, velocityY = body.rb.velocity.y,
			positionX = body.transform.position.x, positionY = body.transform.position.y
		}
	});
}))()
