// recipe: lab-dialogue
// args: mode=s
// Observe the native scientist, announcer and player bubble channels separately.
// "hit" invokes only the native endpoint called by a shot; no network state is staged.
((System.Func<string>)(() => {
	var lab = EndLabScript.instance;
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (lab == null || body == null) return "{\"ok\":false,\"error\":\"no-lab\"}";
	var mode = {{s:mode}};
	if (mode == "hit") lab.BeginEscapeSequence();
	if (mode == "chip" || mode == "remove") WorldGeneration.world.SetUnchipped(mode == "remove");
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = HarmonyLib.Traverse.Create(adapter).Field("_domains").GetValue();
	var story = HarmonyLib.Traverse.Create(HarmonyLib.Traverse.Create(domains).Field("Story").GetValue());
	var state = story.Field("_decision").GetValue();
	if (mode == "watch" && camera.endScreen.gameObject.activeSelf
		&& story.Property("CanSpectate").GetValue<bool>() && !PauseHandler.paused) {
		camera.ToMainMenu();
	}
	var decision = HarmonyLib.Traverse.Create(state);
	var world = (CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl));
	var gate = (CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState));
	var red = lab.lights.Count(l => l && l.GetComponent<SpriteRenderer>().color.r > 0.19f && l.GetComponent<SpriteRenderer>().color.g < 0.02f);
	var songs = MusicManager.main.biomeMusic[11].songs;
	var music = MusicManager.main.GetComponents<AudioSource>().Where(a => a && a.isPlaying && a.clip &&
		(a.clip == songs[1] || a.clip == songs[2])).Select(a => new { a.clip.name, a.volume, mixed = !a.isVirtual, priority = a.priority }).ToArray();
	var scientist = lab.scientistAnim;
	var collider = scientist.GetComponent<UnityEngine.Collider2D>();
	var speakers = UnityEngine.Object.FindObjectsByType<Talker>(UnityEngine.FindObjectsSortMode.None)
		.Where(t => t == lab.scientistTalker || t == lab.announcer || t.body != null)
		.Select(t => {
			var display = t.text;
			var screen = display != null && UnityEngine.Camera.main != null
				? UnityEngine.Camera.main.WorldToScreenPoint(display.transform.position)
				: UnityEngine.Vector3.zero;
			return new {
				role = t == lab.scientistTalker ? "scientist" : t == lab.announcer ? "announcer" : t == body.talker ? "self" : "remote",
				body = t.body != null, trader = t.trader != null, speaking = !t.FinishedTalking(),
				line = HarmonyLib.Traverse.Create(t).Field("currentString").GetValue<string>(),
				renderedLine = display == null ? "" : display.text,
				displayActive = display != null && display.enabled && display.gameObject.activeInHierarchy && display.color.a > 0.01f,
				screenX = screen.x, screenY = screen.y
			};
		}).ToArray();
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, lab.doingEscape, localBodyId = body.GetInstanceID(), cameraBound = body == HarmonyLib.Traverse.Create(domains).Field("Run").Property("LocalBody").GetValue<Body>(),
		watching = ((CasualtiesUnknownOnline.Runtime.Session.World.ISpectatorControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.ISpectatorControl))).IsWatching, world.HasCommittedRunBaseline, gate.StoryHint,
		mixed = decision.Property("Mixed").GetValue<bool>(), known = decision.Property("RosterKnown").GetValue<bool>(),
		open = decision.Property("AttacksOpen").GetValue<bool>(), finished = decision.Property("EveryoneFinished").GetValue<bool>(),
		phase = story.Field("_phase").GetValue().ToString(), waiting = story.Property("Waiting").GetValue<bool>(),
		note = ScrollableText.textExists, normal = story.Field("_normalDoor").GetValue<bool>(),
		decision = state == null ? "" : state.ToString(),
		outcome = story.Field("_receipt").GetValue<int>(), frozen = WorldGeneration.world.cutsceneActive, body.rb.simulated,
		visible = body.transform.root.GetComponentsInChildren<SpriteRenderer>().Any(s => s.enabled && !s.forceRenderingOff),
		receipt = camera.endScreen.gameObject.activeSelf, scientistEnabled = collider != null && collider.enabled,
		WorldGeneration.unchipped, camera.blockItemUsage, body.forceWalk, body.forceNoMovement, body.adrenaline,
		scientistX = scientist.transform.position.x, speakers, red, music, body.focusedLevel, x = body.transform.position.x, y = body.transform.position.y,
		exitX = lab.exitPoint.x, exitY = lab.exitPoint.y
	});
}))()
