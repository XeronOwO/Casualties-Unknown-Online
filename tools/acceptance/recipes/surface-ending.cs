// recipe: surface-ending
// args: mode=s
// serves: ending, ending-identities, merc-lifecycle
// returns: ok, depth, frame, arrivalFrame, bodyInstance, aboveExit, savePanel, alive, frozen, waiting, waitingForParty, scarf, remoteScarf, coroutine, active, textVisible, artworkVisible, endScreenActive, receiptPanelReady, receiptConfirmSent, receiptX, receiptY, ending, route, localSteamId, mercenaryEndingPlayers, mercRosterCount, departed, remoteMercDeparted, observer, bodyVisible, bodySimulated, scarfWorn, menuReady, watchOffered, watching, attached, observerHint
//
// Stages the body's arrival at the native surface threshold and reads the live cutscene.
// WorldGeneration.Update still checks the body and selects the native branch.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var world = WorldGeneration.world;
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (world == null || body == null) { return "{\"ok\":false,\"error\":\"no-world-body\"}"; }
	const System.Reflection.BindingFlags staticFlags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var arrival = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.SurfaceExitArrival, CasualtiesUnknownOnline.Acceptance", true);
	if (mode == "reach") { arrival.GetMethod("Stage", staticFlags).Invoke(null, new object[] { world, body }); }
	// Enter the native final note directly to isolate the party barrier from the surgery case.
	if (mode == "escape-note") {
		if (world.biomeDepth != 11 || !WorldGeneration.unchipped || !EndLabScript.instance || !EndLabScript.instance.doingEscape ||
			world.cutsceneActive || !body.alive) return "{\"ok\":false,\"error\":\"not-escaping\"}";
		body.forceNoMovement = true;
		world.StartCoroutine(world.EscapeEnding());
	}
	var receiptConfirmSent = false;
	var receiptTarget = new UnityEngine.Vector2(-336f, -934f);
	if (mode == "confirm-receipt") {
		var camera = PlayerCamera.main;
		if (world.biomeDepth != 10 || camera == null || !camera.endScreen.gameObject.activeSelf
			|| !camera.deathStats.anchoredPosition.Equals(receiptTarget)) {
			return "{\"ok\":false,\"error\":\"merc-receipt-not-ready\"}";
		}
		var button = camera.deathStats.GetComponent<UnityEngine.UI.Button>();
		if (button == null || !button.interactable) { return "{\"ok\":false,\"error\":\"merc-receipt-button-not-ready\"}"; }
		button.onClick.Invoke();
		receiptConfirmSent = true;
	}
	var arrivalFrame = (int)arrival.GetProperty("AppliedFrame", staticFlags).GetValue(null, null);
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = HarmonyLib.Traverse.Create(adapter).Field("_domains").GetValue();
	var story = HarmonyLib.Traverse.Create(HarmonyLib.Traverse.Create(domains).Field("Story").GetValue());
	var storyDecision = story.Field("_decision").GetValue();
	var storyReceipt = story.Field("_receipt").GetValue<int>();
	var storyPhase = story.Field("_phase").GetValue().ToString();
	var mercObserver = story.Field("_mercObserver").GetValue<bool>();
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)) as CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl;
	var ending = control.CurrentRunEnding;
	var gate = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
	var mercenaryPlayers = control.MercenaryEndingPlayers;
	var route = "SurfaceBreach";
	foreach (var id in mercenaryPlayers) if (id == session.LocalSteamId) { route = "Merc"; break; }
	var remoteScarf = false;
	foreach (var row in kernel.QueryItems().Values) {
		if (row.Identity.DefinitionId != "mercscarf") continue;
		var root = row.Location;
		if (root.Kind.ToString() == "Contained" && kernel.QueryItems().TryGetValue(root.ParentItemId, out var parent)) root = parent.Location;
		if (root.Kind.ToString() == "Carried" && root.Owner.Value != session.LocalSteamId) {
			remoteScarf = true;
			break;
		}
	}
	var artworkVisible = world.cutsceneUnder.gameObject.activeSelf;
	var receiptPosition = PlayerCamera.main.deathStats.anchoredPosition;
	var receiptPanelReady = PlayerCamera.main.endScreen.gameObject.activeSelf
		&& receiptPosition.Equals(receiptTarget);
	if (mode == "advance" && world.cutsceneActive) {
		if (ScrollableText.textExists) {
			var note = (GameObject)typeof(ScrollableText).GetField("textObj", staticFlags).GetValue(null);
			var page = note.GetComponent<ScrollableText>();
			// Walk the actual reveal and advance steps on separate rendered frames.
			// Waiting for a transport round trip per step can exhaust the story budget.
			const string key = "CUO.acceptance.story.advancing";
			var domain = System.AppDomain.CurrentDomain;
			if (domain.GetData(key) as int? != page.GetInstanceID()) {
				domain.SetData(key, page.GetInstanceID());
				System.Collections.IEnumerator Advance() {
					var closing = HarmonyLib.Traverse.Create(page).Field("toClose");
					var end = new WaitForEndOfFrame();
					while (page && page.isActiveAndEnabled && world && world.cutsceneActive && !closing.GetValue<bool>()) {
						page.Skip();
						yield return end;
					}
				}
				world.StartCoroutine(Advance());
			}
		}
		else if (artworkVisible) { mode = world.biomeDepth == 11 ? "escape-press" : "press"; }
	}
	if (mode == "press" || mode == "escape-press" || mode == "release") {
		var input = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.EndingArtworkInput, CasualtiesUnknownOnline.Acceptance", true);
		if (mode == "release") { input.GetMethod("Release", staticFlags).Invoke(null, null); }
		else {
			var coroutineName = mode == "escape-press" ? nameof(WorldGeneration.EscapeEnding)
				: route == "Merc" ? nameof(WorldGeneration.MercEnding) : nameof(WorldGeneration.SurfaceBreachCutscene);
			input.GetMethod("Press", staticFlags).Invoke(null, new object[] { coroutineName });
		}
	}
	Item scarf;
	var hasScarf = body.FindByIdThorough("mercscarf", out scarf);
	if (mode == "wear" && hasScarf && !body.GetAllWearables().Contains(scarf)) body.WearWearable(scarf);
	var scarfWorn = hasScarf && body.GetAllWearables().Contains(scarf) && !body.HoldingItem(scarf);
	var spectator = (CasualtiesUnknownOnline.Runtime.Session.World.ISpectatorControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.ISpectatorControl));
	var cameraService = HarmonyLib.Traverse.Create(domains).Field("Spectator").GetValue();
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var screen = PlayerCamera.main.endScreen.gameObject;
	UnityEngine.UI.Button menu = null;
	if (mercObserver && screen.activeSelf) {
		foreach (var candidate in screen.transform.root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) {
			if (!candidate.isActiveAndEnabled || !candidate.interactable) continue;
			for (var i = 0; i < candidate.onClick.GetPersistentEventCount(); i++) {
				var name = candidate.onClick.GetPersistentMethodName(i);
				if (name == "ToMainMenu" || name == "SaveAndExit") { menu = candidate; break; }
			}
			if (menu != null) break;
		}
	}
	var label = menu == null ? null : menu.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
	var watchOffered = label != null && label.text == locale.T("spectator.receipt_enter");
	if (mode == "menu" && menu != null && !PauseHandler.paused) menu.onClick.Invoke();
	if (mode == "stop") spectator.StopWatching();
	if (mode == "resume") {
		foreach (var peer in session.InWorldRemoteSteamIds()) if (spectator.TryWatch(peer)) break;
	}
	var target = cameraService.GetType().GetProperty("WatchTarget", staticFlags).GetValue(null, null) as UnityEngine.Transform;
	var attached = target != null && target != body.transform && WoundView.view != null && WoundView.view.body != null && WoundView.view.body.transform == target;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var coroutine = world.GetType().GetField("cutsceneCoroutine", flags).GetValue(world) != null;
	var active = (bool)world.GetType().GetField("cutsceneActive", flags).GetValue(world);
	var bodyVisible = false;
	var visiblePart = "";
	foreach (var sprite in body.transform.root.GetComponentsInChildren<UnityEngine.SpriteRenderer>(true)) {
		if (!sprite.enabled || !sprite.gameObject.activeInHierarchy || sprite.forceRenderingOff) continue;
		bodyVisible = true;
		if (mercObserver) visiblePart = sprite.gameObject.name;
		break;
	}
	var bodySimulated = false;
	foreach (var physics in body.transform.root.GetComponentsInChildren<UnityEngine.Rigidbody2D>(true)) bodySimulated |= physics.simulated;
	var departed = control.Story.HasDeparted(session.LocalSteamId);
	var remoteMercDeparted = false;
	foreach (var id in session.InWorldRemoteSteamIds()) {
		var isMercenary = false;
		foreach (var mercId in mercenaryPlayers) if (mercId == id) { isMercenary = true; break; }
		if (isMercenary && control.Story.HasDeparted(id)) { remoteMercDeparted = true; break; }
	}
	var routeIds = "[" + string.Join(",", mercenaryPlayers) + "]";
	return "{\"ok\":true,\"depth\":" + world.biomeDepth + ",\"frame\":" + UnityEngine.Time.frameCount
		+ ",\"arrivalFrame\":" + arrivalFrame
		+ ",\"bodyInstance\":" + body.GetInstanceID()
		+ ",\"aboveExit\":" + (body.transform.position.y > world.halfHeight - 5f ? "true" : "false")
		+ ",\"savePanel\":" + (world.savePanel.activeSelf ? "true" : "false")
		+ ",\"alive\":" + (body.alive ? "true" : "false")
		+ ",\"frozen\":" + (body.forceNoMovement && body.rb.constraints == RigidbodyConstraints2D.FreezeAll ? "true" : "false")
		+ ",\"waiting\":" + (gate != null && gate.IsWaitingForReady ? "true" : "false")
		+ ",\"waitingForParty\":" + (control.Story.WaitingForSurfaceParty ? "true" : "false")
		+ ",\"storyReceipt\":" + storyReceipt
		+ ",\"storyDecision\":\"" + storyDecision + "\""
		+ ",\"storyPhase\":\"" + storyPhase + "\""
		+ ",\"scarf\":" + (hasScarf ? "true" : "false")
		+ ",\"scarfWorn\":" + (scarfWorn ? "true" : "false")
		+ ",\"menuReady\":" + (menu != null ? "true" : "false")
		+ ",\"watchOffered\":" + (watchOffered ? "true" : "false")
		+ ",\"watching\":" + spectator.WatchingSteamId
		+ ",\"attached\":" + (attached ? "true" : "false")
		+ ",\"observerHint\":" + (gate != null && !string.IsNullOrEmpty(gate.StoryHint) ? "true" : "false")
		+ ",\"remoteScarf\":" + (remoteScarf ? "true" : "false")
		+ ",\"coroutine\":" + (coroutine ? "true" : "false")
		+ ",\"active\":" + (active ? "true" : "false")
		+ ",\"textVisible\":" + (ScrollableText.textExists ? "true" : "false")
		+ ",\"artworkVisible\":" + (artworkVisible ? "true" : "false")
		+ ",\"endScreenActive\":" + (PlayerCamera.main.endScreen.gameObject.activeSelf ? "true" : "false")
		+ ",\"receiptPanelReady\":" + (receiptPanelReady ? "true" : "false")
		+ ",\"receiptConfirmSent\":" + (receiptConfirmSent ? "true" : "false")
		+ ",\"receiptX\":" + receiptPosition.x.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"receiptY\":" + receiptPosition.y.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"ending\":\"" + ending + "\""
		+ ",\"route\":\"" + route + "\""
		+ ",\"localSteamId\":" + session.LocalSteamId
		+ ",\"mercenaryEndingPlayers\":" + routeIds
		+ ",\"mercRosterCount\":" + mercenaryPlayers.Count
		+ ",\"departed\":" + (departed ? "true" : "false")
		+ ",\"remoteMercDeparted\":" + (remoteMercDeparted ? "true" : "false")
		+ ",\"observer\":" + (mercObserver ? "true" : "false")
		+ ",\"visiblePart\":\"" + visiblePart + "\""
		+ ",\"bodyVisible\":" + (bodyVisible ? "true" : "false")
		+ ",\"bodySimulated\":" + (bodySimulated ? "true" : "false") + "}";
}))()
