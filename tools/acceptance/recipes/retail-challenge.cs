// recipe: retail-challenge
// args: mode=s member=s
// serves: retail-layer-9, retail-layer-9-desolate
// returns: ok, enabled, noGuarantee, permanent, components, tolerance, amount, reception, actual, attempted, rolled, time, memberRolled, memberTime, memberAmount, hostKnown, memberKnown, hostResult, memberResult, edge, rock, grounded, carried, held, hostItem, memberItem
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var member = ulong.Parse({{s:member}});
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var world = WorldGeneration.world;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null || world == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var edge = false;
	var rock = false;
	var grounded = false;
	if (mode == "edge") {
		var field = HarmonyLib.AccessTools.Field(typeof(Body), "standingOn");
		var oldSurface = field.GetValue(body);
		var oldPosition = body.transform.position;
		var oldGrounded = body.grounded;
		var oldSleep = body.curSleep;
		var col = body.col;
		var mask = LayerMask.GetMask("Ground");
		// Sample an actual empty stretch of the lower boundary and leave in the same game-thread call.
		try {
			foreach (var wall in GameObject.FindGameObjectsWithTag("MapEdge")) {
				var barrier = wall.GetComponent<Collider2D>();
				if (barrier == null || barrier.bounds.center.y >= 0 || barrier.bounds.size.x < barrier.bounds.size.y) continue;
				var bounds = barrier.bounds;
				for (float x = bounds.min.x + 5; x < bounds.max.x - 5; x += 4f) {
					var centre = new Vector2(x, bounds.max.y + col.size.y * 0.5f + col.edgeRadius + 0.05f);
					var hit = Physics2D.BoxCast(centre, col.size, 0f, Vector2.down, col.edgeRadius + 0.2f, mask);
					if (hit.collider != barrier || world.GetBlock(hit.point + new Vector2(-0.5f, -0.5f)) != 0
						|| world.GetBlock(hit.point + new Vector2(0.5f, -0.5f)) != 0) continue;
					body.transform.position = centre - col.offset;
					field.SetValue(body, world.GetBlockInfo(0));
					body.grounded = true;
					HarmonyLib.AccessTools.Method(typeof(Body), "HandleGroundedState").Invoke(body, null);
					var surface = (BlockInfo)field.GetValue(body);
					var expected = world.GetBlockInfo(1);
					edge = true;
					grounded = body.grounded;
					rock = surface.name == expected.name && surface.health == expected.health && surface.stepsound == expected.stepsound;
					break;
				}
				if (edge) break;
			}
		} finally {
			body.transform.position = oldPosition;
			body.grounded = oldGrounded;
			body.curSleep = oldSleep;
			field.SetValue(body, oldSurface);
			Physics2D.SyncTransforms();
		}
	}
	if (mode == "roll") {
		if (world.biomeDepth != 8 || body.triedRollingLastStand) return "{\"ok\":false,\"error\":\"not-ready\"}";
		var curve = body.lastLastChanceHappiness;
		try {
			// Pin ordinary probability to zero, leaving the release's depth rule as the only way to succeed.
			body.lastLastChanceHappiness = AnimationCurve.Constant(0, 100, 0);
			body.TryLastStand();
		} finally { body.lastLastChanceHappiness = curve; }
	}
	var memberRolled = false;
	var memberTime = 0f;
	var memberAmount = 0f;
	if (mode == "saved") {
		var service = typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore);
		var store = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore)services.GetService(service);
		var saved = store.GetSavedCharacter(member);
		if (saved != null && saved.Health != null) {
			memberRolled = saved.Health.SuccesfullyRolledLastStand;
			memberTime = saved.Health.LastStandTime;
			memberAmount = saved.Health.OpiateAmount;
		}
	}
	var hostKnown = false;
	var memberKnown = false;
	var hostResult = false;
	var memberResult = false;
	var players = kernel.QueryPlayers();
	if (players != null) foreach (var player in players.Players) {
		var success = player.Body != null && player.Body.SuccesfullyRolledLastStand;
		if (player.SteamId == session.HostSteamId) { hostKnown = true; hostResult = success; }
		if (player.SteamId == member) { memberKnown = true; memberResult = success; }
	}
	var pain = body.GetComponent<Painkillers>();
	var held = "";
	var carried = 0;
	var hostItem = "";
	var memberItem = "";
	for (int i = 0; i < body.slots.Length; i++) {
		var item = body.GetItem(i);
		if (item == null || item.id != "heroin") continue;
		var stamp = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		held += "/" + (stamp == null ? "none" : stamp.Id.ToString());
	}
	foreach (var row in kernel.QueryItems().Values) {
		if (row.Identity.DefinitionId != "heroin" || row.Location.Kind != CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.Carried) continue;
		carried++;
		if (row.Location.Owner.Value == session.HostSteamId) hostItem += "/" + row.Identity.InstanceId;
		if (row.Location.Owner.Value == member) memberItem += "/" + row.Identity.InstanceId;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, enabled = WorldGeneration.GetRunSettingBool("permanentaddiction"),
		noGuarantee = WorldGeneration.GetRunSettingBool("cuonolaststandguarantee"), attempted = body.triedRollingLastStand,
		carried, held, hostItem, memberItem,
		permanent = pain != null && pain.permanent, components = body.GetComponents<Painkillers>().Length,
		tolerance = pain == null ? 0f : pain.opiateTolerance, amount = pain == null ? 0f : pain.opiateAmount,
		reception = pain == null ? 0f : pain.opiateReception, actual = pain == null ? 0f : pain.actualOpiateReception,
		rolled = body.succesfullyRolledLastStand, time = body.lastStandTime, memberRolled, memberTime, memberAmount,
		hostKnown, memberKnown, hostResult, memberResult, edge, rock, grounded });
}))()
