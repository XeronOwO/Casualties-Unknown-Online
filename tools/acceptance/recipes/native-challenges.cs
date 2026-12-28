// recipe: native-challenges
// args: mode=s member=s
// serves: native-challenges, native-pursuit, native-challenge-return
// returns: ok, depth, mask, start, active, visible, images, visual, distance, gap, paused, hidden, missing, injury, guestMissing, guestInjured, guestProgress, progress, frame
// Position the real pursuer. Only Observer.Update may inflict a catch.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var member = ulong.Parse({{s:member}});
	var world = WorldGeneration.world;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	var observer = Observer.main;
	if (!world || !body || !observer || world.generatingWorld || world.cutsceneActive || body.forceWalk
		|| world.timeSinceFinishedGeneration < 1f) return "{\"ok\":false,\"error\":\"entering\"}";

	var source = observer.GetComponent<SpriteRenderer>();
	var active = (bool)HarmonyLib.AccessTools.Field(typeof(Observer), "immortalSnail").GetValue(observer);
	var mask = "";
	foreach (var key in new[] { "permanentaddiction", "mindwiped", "zeroskills", "blind", "amputee", "immortalsnail" }) {
		mask += WorldGeneration.GetRunSettingBool(key) ? "1" : "0";
	}
	var point = body.transform.position;
	var paused = false;
	var hidden = false;
	if (active && mode == "test") {
		var original = body.consciousness;
		var walk = body.forceWalk;
		try {
			observer.transform.position = point + Vector3.up * 40f;
			body.consciousness = 0f;
			var before = observer.transform.position;
			observer.Update();
			paused = before == observer.transform.position;
			body.forceWalk = true;
			observer.Update();
			hidden = !source.enabled;
		} finally {
			body.forceWalk = walk;
			body.consciousness = original;
			observer.Update();
		}
	}
	if (active && (mode == "left" || mode == "right" || mode == "top" || mode == "away" || mode == "hit")) {
		var offset = mode == "hit" ? Vector3.zero : mode == "away" ? Vector3.up * 75f
			: mode == "top" ? Vector3.up * 7f : new Vector3(mode == "left" ? -6f : 6f, 3f);
		observer.transform.position = point + offset;
		observer.Update();
	}
	if (mode == "progress") {
		body.skills.STR = 2;
		body.skills.UpdateExpBoundaries();
		body.skills.expSTR = body.skills.minSTR;
	}
	var native = Skills.BaseSkills(body.charType);
	var addiction = body.GetComponents<Painkillers>();
	var wipes = body.GetComponents<MindwipeScript>();
	var doses = 0;
	for (var i = 0; i < body.slots.Length; i++) {
		var item = body.GetItem(i);
		if (item && item.id == "heroin") doses++;
	}
	var pegs = 0;
	foreach (var index in new[] { 3, 6, 9, 12 }) {
		var info = body.limbs[index].prostheticInfo;
		if (info.hasProsthetic && info.itemId == "peglimb") pegs++;
	}
	var face = body.GetComponentInChildren<FacialExpression>();
	var start = (mask[0] == '1' ? addiction.Length == 1 && addiction[0].permanent && addiction[0].opiateTolerance >= 40f && doses == 1 : addiction.Length == 0 && doses == 0)
		&& (mask[1] == '1' ? wipes.Length == 1 && wipes[0].active : wipes.Length == 0)
		&& body.skills.STR == (mask[2] == '1' ? 0 : native[0]) && body.skills.RES == (mask[2] == '1' ? 0 : native[1])
		&& body.skills.INT == (mask[1] == '1' || mask[2] == '1' ? 0 : native[2])
		&& (mask[3] == '1' ? body.eyeGone && body.bothEyesGone && face && face.eyeTimeHealed >= 500f : !body.eyeGone && !body.bothEyesGone)
		&& pegs == (mask[4] == '1' ? 4 : 0) && active == (mask[5] == '1');
	var progress = body.skills.STR == 2 && pegs == 4 && body.bothEyesGone && face && face.eyeTimeHealed >= 500f
		&& wipes.Length == 1 && wipes[0].active && addiction.Length == 1 && addiction[0].permanent;

	var images = 0;
	var visual = false;
	var gap = -1f;
	var remoteX = 0f;
	foreach (var image in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>()) {
		if (!image.enabled || image.name != "CUO Remote Pursuer") continue;
		images++;
		var pos = image.transform.position;
		gap = Vector2.Distance(pos, observer.transform.position);
		remoteX = pos.x;
		visual = image.sprite == source.sprite && Mathf.Abs(image.color.a - source.color.a * 0.25f) < 0.005f && image.color.a > 0f
			&& image.sortingLayerID == source.sortingLayerID && image.sortingOrder < source.sortingOrder
			&& image.GetComponents<Component>().Length == 2;
	}
	var otherSide = (remoteX - point.x) * Mathf.Sign(point.x - observer.transform.position.x);
	var frame = "";
	if (mode == "apart" || mode == "overlap") {
		var root = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		if (string.IsNullOrEmpty(root) || !System.IO.Path.IsPathRooted(root)) return "{\"ok\":false,\"error\":\"missing-isolation\"}";
		frame = "pursuit-" + mode + "-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + Time.frameCount + ".png";
		ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(root)), frame));
	}
	var missing = 0;
	foreach (var limb in body.limbs) if (limb.dismembered) missing++;
	var injury = body.limbs[0].skinHealth < 10f && body.limbs[1].muscleHealth < 10f && body.limbs[2].muscleHealth < 10f;
	var guestMissing = 0;
	var guestInjured = false;
	var guestProgress = false;
	var shuttle = false;
	var stagedShuttle = false;
	var looseDoses = 0;
	var totalDoses = 0;
	if (member != 0 && mask[0] == '1') {
		var type = typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority);
		var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(type);
		var opened = (int)CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.ShuttleDoorOpened;
		var entities = kernel.QueryWorldEntities();
		if (entities != null) {
			foreach (var entry in entities.Consumptions) if (entry.Kind == opened) shuttle = true;
		}
		if (mode == "shuttle" && !shuttle && UnityEngine.Object.FindObjectsOfType<ShuttleStartOpen>(true).Length == 0) {
			// Reproduce an expired animation even when this seed generated no shuttle.
			var control = typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl);
			var service = (CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(control);
			service.ReportTrapConsumed(CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.ShuttleDoorOpened, 0f, 505f, 0);
			stagedShuttle = true;
		}
		foreach (var row in kernel.QueryItems().Values) {
			if (row.Identity.DefinitionId != "heroin" || row.Location.Kind.ToString() == "Terminal") continue;
			totalDoses++;
			if (row.Location.Kind.ToString() == "World") looseDoses++;
		}
	}
	if (member != 0) {
		var service = typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore);
		var store = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(service);
		var record = store.GetSavedCharacter(member);
		if (record != null) {
			var severe = 0;
			foreach (var limb in record.Limbs) {
				if (limb.Dismembered) guestMissing++;
				if (limb.Index == 0 && limb.SkinHealth < 10f || (limb.Index == 1 || limb.Index == 2) && limb.MuscleHealth < 10f) severe++;
			}
			guestInjured = severe == 3;
			guestProgress = record.Skills != null && record.Skills.Strength == 2;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, depth = world.biomeDepth, mask, start, active, visible = source.enabled, images, visual, gap, remoteX, otherSide,
		distance = Vector2.Distance(observer.transform.position, point), paused, hidden, missing, injury, guestMissing, guestInjured,
		guestProgress, progress, frame, doses, looseDoses, totalDoses, shuttle, stagedShuttle, elapsed = world.timeSinceFinishedGeneration, pegs, pain = addiction.Length, wipes = wipes.Length, blind = body.bothEyesGone,
		healed = face ? face.eyeTimeHealed : -1f, str = body.skills.STR, res = body.skills.RES, intelligence = body.skills.INT,
		conscious = body.conscious, bleed = body.limbs[0].bleedAmount
	});
}))()
