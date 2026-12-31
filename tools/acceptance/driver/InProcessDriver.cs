// The in-process driver the suite's `drive` verb and every case use; it replaces the deleted
// tools/acceptance/drive-in-process.ps1.
//
// The suite substitutes COMMAND, ARGUMENT and TEXT and sends this file as one HotRepl eval
// snippet; the snippet returns one JSON object as a string. It never uses OS-level input: it enters the
// live Online UI at the frame's registered action table, handing the real control ids the same intent
// payloads the native surface view emits, so the plugin's own policies (LobbySwitchActions and the
// native run-start gate) decide.
//
// Written for the Mono.CSharp evaluator the BepInEx host selects: C# 7.x, no usings, fully qualified
// names, and one top-level expression whose value is the result. The evaluator's REPL cannot emit a
// closure for a lambda nested in another lambda, so every helper below is CAPTURE-FREE: its state
// travels as a parameter, or as a const (which the compiler inlines). That is a limit of the evaluator,
// not a style choice — a capturing inner lambda fails at run time.

(new System.Func<string>(() => {
	var command = "{{COMMAND}}";
	var argument = "{{ARGUMENT}}";
	var text = "{{TEXT}}";

	const System.Reflection.BindingFlags instanceFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags staticFlags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

	// ---- JSON output --------------------------------------------------------------------------
	var escape = new System.Func<string, string>((value) => {
		if (value == null) { return ""; }
		var builder = new System.Text.StringBuilder();
		for (var i = 0; i < value.Length; i++) {
			var c = value[i];
			if (c == '\\' || c == '"') { builder.Append('\\').Append(c); }
			else if (c == '\n') { builder.Append("\\n"); }
			else if (c == '\r') { builder.Append("\\r"); }
			else if (c == '\t') { builder.Append("\\t"); }
			else if (c < ' ') { builder.Append(' '); }
			else { builder.Append(c); }
		}
		return builder.ToString();
	});
	var finish = new System.Func<System.Collections.Generic.List<string>, string>((list) => "{" + string.Join(",", list.ToArray()) + "}");
	var putText = new System.Action<System.Collections.Generic.List<string>, System.Func<string, string>, string, string>((list, esc, key, value) => list.Add("\"" + esc(key) + "\":\"" + esc(value) + "\""));
	var putRaw = new System.Action<System.Collections.Generic.List<string>, System.Func<string, string>, string, string>((list, esc, key, value) => list.Add("\"" + esc(key) + "\":" + value));
	var fail = new System.Func<System.Func<string, string>, string, string, string>((esc, code, detail) => "{\"ok\":false,\"error\":\"" + esc(code) + "\",\"detail\":\"" + esc(detail) + "\"}");
	var quoteList = new System.Func<System.Func<string, string>, System.Collections.Generic.List<string>, string>((esc, list) => {
		var items = new string[list.Count];
		for (var i = 0; i < list.Count; i++) { items[i] = "\"" + esc(list[i]) + "\""; }
		return "[" + string.Join(",", items) + "]";
	});

	// ---- reflection access --------------------------------------------------------------------
	var findField = new System.Func<object, string, object>((target, name) => {
		if (target == null) { return null; }
		var field = target.GetType().GetField(name, instanceFlags);
		return field == null ? null : field.GetValue(target);
	});
	var findProperty = new System.Func<object, string, object>((target, name) => {
		if (target == null) { return null; }
		var property = target.GetType().GetProperty(name, instanceFlags);
		return property == null || !property.CanRead ? null : property.GetValue(target, null);
	});
	var findMethodWith = new System.Func<object, string, int, System.Reflection.MethodInfo>((target, name, parameterCount) => {
		if (target == null) { return null; }
		var methods = target.GetType().GetMethods(instanceFlags);
		for (var i = 0; i < methods.Length; i++) {
			if (methods[i].Name == name && methods[i].GetParameters().Length == parameterCount) { return methods[i]; }
		}
		return null;
	});
	var readBool = new System.Func<object, string, bool>((target, name) => {
		if (target == null) { return false; }
		var field = target.GetType().GetField(name, instanceFlags);
		if (field == null) { return false; }
		var value = field.GetValue(target);
		return value == null ? false : System.Convert.ToBoolean(value);
	});
	var pageName = new System.Func<object, string>((state) => {
		if (state == null) { return ""; }
		var field = state.GetType().GetField("Page", instanceFlags);
		if (field == null) { return ""; }
		var page = field.GetValue(state);
		return page == null ? "" : page.ToString();
	});
	var controlIds = new System.Func<System.Collections.IDictionary, System.Collections.Generic.List<string>>((table) => {
		var ids = new System.Collections.Generic.List<string>();
		if (table != null) {
			foreach (var key in table.Keys) { ids.Add(System.Convert.ToString(key)); }
			ids.Sort(System.StringComparer.Ordinal);
		}
		return ids;
	});
	var unwrap = new System.Func<System.Exception, string>((thrown) => {
		var inner = thrown is System.Reflection.TargetInvocationException && thrown.InnerException != null
			? thrown.InnerException
			: thrown;
		return inner.GetType().Name + ": " + inner.Message;
	});

	// The live CUO plugin: the Online UI host is constructed by the plugin and never registered in the
	// container, so the plugin object is the one handle to it. BepInEx's own table answers first; a
	// scene scan is the fallback for a host whose table cannot be read.
	object plugin = null;
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = 0; i < assemblies.Length && plugin == null; i++) {
		System.Type chainloader = null;
		try { chainloader = assemblies[i].GetType("BepInEx.Bootstrap.Chainloader", false); }
		catch { chainloader = null; }
		var infosProperty = chainloader == null ? null : chainloader.GetProperty("PluginInfos", staticFlags);
		var infos = infosProperty == null ? null : (infosProperty.GetValue(null, null) as System.Collections.IDictionary);
		if (infos == null) { continue; }
		foreach (System.Collections.DictionaryEntry entry in infos) {
			var instance = findProperty(entry.Value, "Instance") ?? findField(entry.Value, "Instance");
			if (instance != null && instance.GetType().FullName == "CasualtiesUnknownOnline.Plugin") { plugin = instance; break; }
		}
	}
	if (plugin == null) {
		var behaviours = UnityEngine.Object.FindObjectsOfType(typeof(UnityEngine.MonoBehaviour), true);
		for (var i = 0; i < behaviours.Length; i++) {
			var behaviour = behaviours[i];
			if (behaviour == null) { continue; } // Unity object ==
			if (behaviour.GetType().FullName == "CasualtiesUnknownOnline.Plugin") { plugin = behaviour; break; }
		}
	}

	// The runtime host owns a private DontDestroyOnLoad GameObject. Read its reference from the
	// resolver-safe BepInEx entry instead of assuming it shares BepInEx_Manager's GameObject.
	var host = plugin == null ? null : findField(plugin, "_host");
	var onlineUiHost = findField(host, "_onlineUi");
	var overlay = findField(onlineUiHost, "_onlineUi");
	var window = findProperty(overlay, "Window");
	var windowState = findProperty(window, "State");
	var actions = findField(overlay, "_actions") as System.Collections.IDictionary;

	// The container's public services: the facts this driver reports, and the role the launcher
	// click would carry.
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var steam = services == null ? null : (services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Steam.SteamService)) as CasualtiesUnknownOnline.Runtime.Steam.SteamService);
	var session = services == null ? null : (services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService)) as CasualtiesUnknownOnline.Runtime.Session.SessionService);
	var presence = services == null ? null : (services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IWorldPresenceQuery)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IWorldPresenceQuery);
	var gate = services == null ? null : (services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IStartGateState);
	var kernelType = System.Type.GetType("CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority, CasualtiesUnknownOnline.Runtime");
	var kernelOwner = kernelType == null || services == null ? null : services.GetService(kernelType);
	var kernelRun = kernelOwner == null ? null : kernelOwner.GetType().GetMethod("QueryRun").Invoke(kernelOwner, null);
	var runIdProperty = kernelRun == null ? null : kernelRun.GetType().GetProperty("RunId");
	var runId = runIdProperty == null ? 0UL : System.Convert.ToUInt64(runIdProperty.GetValue(kernelRun, null), System.Globalization.CultureInfo.InvariantCulture);

	var fields = new System.Collections.Generic.List<string>();

	// ---- commands -----------------------------------------------------------------------------
	if (command == "ping") {
		if (plugin == null || overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the HotRepl evaluator answered but the CUO Online UI is not reachable in this process");
		}
		putRaw(fields, escape, "ok", "true");
		putRaw(fields, escape, "command", "\"" + escape(command) + "\"");
		putRaw(fields, escape, "plugin", "true");
		putRaw(fields, escape, "overlay", "true");
		putRaw(fields, escape, "steamInit", steam != null && steam.IsInitialized ? "true" : "false");
		putRaw(fields, escape, "controlCount", (actions == null ? 0 : actions.Count).ToString());
		return finish(fields);
	}

	if (command == "state") {
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "plugin", plugin != null ? "true" : "false");
		putRaw(fields, escape, "overlay", overlay != null ? "true" : "false");
		putRaw(fields, escape, "windowVisible", readBool(windowState, "Visible") ? "true" : "false");
		putText(fields, escape, "page", pageName(windowState));
		putText(fields, escape, "lobbyIdInput", System.Convert.ToString(findField(windowState, "LobbyIdInput")));
		putText(fields, escape, "transport", System.Convert.ToString(findField(windowState, "TransportMode")));
		putText(fields, escape, "lobby", steam == null ? "0" : steam.CurrentLobbyId.ToString());
		var role = session == null ? "" : session.Role.ToString();
		putText(fields, escape, "role", role);
		putRaw(fields, escape, "active", session != null && session.SessionActive ? "true" : "false");
		putText(fields, escape, "steamId", session == null ? "" : session.LocalSteamId.ToString());
		putText(fields, escape, "hostId", session == null ? "0" : session.HostSteamId.ToString());
		putRaw(fields, escape, "runId", runId.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "steamInit", steam != null && steam.IsInitialized ? "true" : "false");
		putRaw(fields, escape, "inWorld", presence != null && presence.IsInWorldOrGenerating ? "true" : "false");
		// The session's own scene report, which lands AFTER the game's presence (a rebuilt world answers
		// inWorld while the session still says "not in a world"). Cheat verbs judge this one, so a row that
		// drives them has to be able to wait for it: measured 2026-11-29 00:37:51, the report arrived at
		// 00:37:52.260 and the '/heal @a' one second earlier wrote nothing.
		putRaw(fields, escape, "sessionInWorld", session != null && session.LocalInWorld ? "true" : "false");
		putRaw(fields, escape, "gateWaiting", gate != null && gate.IsWaitingForReady ? "true" : "false");
		putRaw(fields, escape, "guestEntryPending", gate != null && gate.GuestEntryPending ? "true" : "false");
		putText(fields, escape, "gateText", gate == null ? "" : gate.WaitingText);
		putRaw(fields, escape, "controls", quoteList(escape, controlIds(actions)));
		var memberIds = new System.Text.StringBuilder();
		if (session != null) { foreach (var memberId in ((CasualtiesUnknownOnline.Runtime.Session.ISessionControl)session).InWorldRemoteSteamIds()) { if (memberIds.Length > 0) { memberIds.Append(","); } memberIds.Append("" + memberId.ToString() + ""); } }
		putRaw(fields, escape, "members", "[" + memberIds.ToString() + "]");
		var handshakenMembers = new System.Collections.Generic.List<string>();
		if (session != null && role == "Host") {
			foreach (var member in session.Members) {
				if (member.Handshaken && member.SteamId != session.LocalSteamId) {
					handshakenMembers.Add(member.SteamId.ToString(System.Globalization.CultureInfo.InvariantCulture));
				}
			}
		}
		putRaw(fields, escape, "handshakenMembers", quoteList(escape, handshakenMembers));
		return finish(fields);
	}

	if (command == "open-window") {
		if (overlay == null || windowState == null) {
			return fail(escape, "no-online-ui", "the CUO Online UI is not reachable in this process");
		}
		if (!readBool(windowState, "Visible")) {
			var toggle = findMethodWith(overlay, "ToggleWindow", 1);
			if (toggle == null) { return fail(escape, "no-toggle", "OnlineUiOverlay.ToggleWindow was not found"); }
			if (session == null) { return fail(escape, "no-session", "SessionService is not available to carry the launcher's role"); }
			toggle.Invoke(overlay, new object[] { session.Role });
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "visible", readBool(windowState, "Visible") ? "true" : "false");
		putText(fields, escape, "page", pageName(windowState));
		return finish(fields);
	}

	// The window is a full overlay: it keeps the pointer, and a staged press lands on it instead of on the
	// game under it. A row that drives the game's own pointer has to take this window down first (measured
	// 2026-11-22: the bandage roll never turned because the press went to the Online UI window above it).
	if (command == "close-window") {
		if (overlay == null || windowState == null) {
			return fail(escape, "no-online-ui", "the CUO Online UI is not reachable in this process");
		}
		if (readBool(windowState, "Visible")) {
			var toggle = findMethodWith(overlay, "ToggleWindow", 1);
			if (toggle == null) { return fail(escape, "no-toggle", "OnlineUiOverlay.ToggleWindow was not found"); }
			if (session == null) { return fail(escape, "no-session", "SessionService is not available to carry the launcher's role"); }
			toggle.Invoke(overlay, new object[] { session.Role });
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "visible", readBool(windowState, "Visible") ? "true" : "false");
		putText(fields, escape, "page", pageName(windowState));
		return finish(fields);
	}

	if (command == "click" || command == "set-text") {
		if (overlay == null || actions == null) {
			return fail(escape, "no-action-table", "the Online UI window is not offering controls in this frame");
		}
		var offered = actions.Contains(argument);
		var applied = false;
		if (offered) {
			var apply = findMethodWith(overlay, "Apply", 1);
			if (apply == null) { return fail(escape, "no-apply", "OnlineUiOverlay.Apply was not found"); }
			CasualtiesUnknownOnline.Runtime.OnlineUi.OnlineUiIntent intent;
			if (command == "click") {
				intent = new CasualtiesUnknownOnline.Runtime.OnlineUi.OnlineUiIntent(
					CasualtiesUnknownOnline.Runtime.OnlineUi.OnlineUiIntentKind.ControlInvoked,
					argument);
			}
			else {
				intent = new CasualtiesUnknownOnline.Runtime.OnlineUi.OnlineUiIntent(
					CasualtiesUnknownOnline.Runtime.OnlineUi.OnlineUiIntentKind.ControlEdited,
					argument,
					text);
			}
			applied = (bool)apply.Invoke(overlay, new object[] { intent });
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putText(fields, escape, "controlId", argument);
		putRaw(fields, escape, "offered", offered ? "true" : "false");
		putRaw(fields, escape, "applied", applied ? "true" : "false");
		putText(fields, escape, "page", pageName(windowState));
		putRaw(fields, escape, "controls", quoteList(escape, controlIds(actions)));
		return finish(fields);
	}

	if (command == "start-run") {
		System.Type preRunType = null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && preRunType == null; i++) {
			preRunType = loaded[i].GetType("PreRunScript", false);
		}
		if (preRunType == null) {
			return fail(escape, "no-prerun-type", "the game's PreRunScript type is not loaded in this process");
		}
		object preRun = null;
		var instanceProperty = preRunType.GetProperty("instance", staticFlags);
		if (instanceProperty != null) { preRun = instanceProperty.GetValue(null, null); }
		if (preRun == null) {
			var instanceField = preRunType.GetField("instance", staticFlags);
			if (instanceField != null) { preRun = instanceField.GetValue(null); }
		}
		if (preRun == null) {
			return fail(escape, "no-prerun-instance", "the game's start screen is not loaded in this client yet");
		}
		var startRun = findMethodWith(preRun, "StartRun", 0);
		if (startRun == null) { return fail(escape, "no-start-run", "PreRunScript.StartRun was not found"); }
		try { startRun.Invoke(preRun, null); }
		catch (System.Exception exception) { return fail(escape, "start-run-failed", unwrap(exception)); }
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "called", "true");
		putRaw(fields, escape, "inWorld", presence != null && presence.IsInWorldOrGenerating ? "true" : "false");
		putRaw(fields, escape, "gateWaiting", gate != null && gate.IsWaitingForReady ? "true" : "false");
		return finish(fields);
	}

	if (command == "block-force") {
		// Test-only fault injection for the host-to-member reconcile: write the host's live table
		// WITHOUT WorldGeneration.SetBlock, so the live BlockPlaced broadcast is not sent. The host's
		// difference table is updated through the same IWorldControl.ReportBlockState the real write
		// path uses, and the next reconcile tick must carry this row to the member.
		if (session == null || session.Role != CasualtiesUnknownOnline.Runtime.Session.SessionRole.Host) {
			return fail(escape, "not-host", "block-force only runs on the host");
		}
		var parts = text.Split(',');
		int forceX;
		int forceY;
		ushort forceBlock;
		if (parts.Length != 3 || !int.TryParse(parts[0], out forceX) || !int.TryParse(parts[1], out forceY) || !ushort.TryParse(parts[2], out forceBlock)) {
			return fail(escape, "bad-args", "expected text=x,y,block");
		}
		System.Type worldType = null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && worldType == null; i++) {
			worldType = loaded[i].GetType("WorldGeneration", false);
		}
		if (worldType == null) { return fail(escape, "no-worldgeneration", "WorldGeneration is not loaded in this process"); }
		var worldField = worldType.GetField("world", staticFlags);
		var world = worldField == null ? null : worldField.GetValue(null);
		if (world == null) { return fail(escape, "no-world", "there is no live world in this client"); }
		var blocksField = worldType.GetField("worldBlocks", instanceFlags);
		var blocks = blocksField == null ? null : blocksField.GetValue(world) as System.Array;
		if (blocks == null || blocks.Rank != 2) { return fail(escape, "no-worldblocks", "WorldGeneration.worldBlocks was not found"); }
		if (forceX < blocks.GetLowerBound(0) || forceX > blocks.GetUpperBound(0) || forceY < blocks.GetLowerBound(1) || forceY > blocks.GetUpperBound(1)) {
			return fail(escape, "out-of-range", "the forced cell is outside the live table");
		}
		blocks.SetValue(forceBlock, forceX, forceY);
		var worldControl = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)) as CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl;
		if (worldControl == null) { return fail(escape, "no-world-control", "IWorldControl is not available"); }
		worldControl.ReportBlockState(forceX, forceY, forceBlock);
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "x", forceX.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "y", forceY.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "block", forceBlock.ToString(System.Globalization.CultureInfo.InvariantCulture));
		return finish(fields);
	}

	if (command == "block-reconcile-now") {
		// Test-only clock advance for the host's reconcile: call the production body with a due
		// timestamp instead of waiting the 60 s step. The step itself is
		// BlockTableReconcilerTests' fact; this action exercises the same difference, wire and log
		// path the pump runs.
		if (session == null || session.Role.ToString() != "Host") {
			return fail(escape, "not-host", "block-reconcile-now only runs on the host");
		}
		// Resolve through the loaded assemblies so the driver template keeps its pinned compile
		// surface; the type is ours, but the template deliberately does not reference the Runtime
		// assembly by name.
		System.Type worldType = null;
		var loadedAssemblies = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loadedAssemblies.Length && worldType == null; i++) {
			worldType = loadedAssemblies[i].GetType("CasualtiesUnknownOnline.Runtime.Session.World.WorldService", false);
		}
		if (worldType == null) { return fail(escape, "no-world-service", "WorldService is not loaded in this process"); }
		var worldService = services.GetService(worldType);
		var pump = worldType.GetMethod("PumpLiveBlockReconcile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(long) }, null);
		if (worldService == null || pump == null) { return fail(escape, "no-world-service", "WorldService.PumpLiveBlockReconcile is not available"); }
		var now = (long)System.Environment.TickCount + 120_000;
		pump.Invoke(worldService, new object[] { now });
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "now", now.ToString(System.Globalization.CultureInfo.InvariantCulture));
		return finish(fields);
	}

	if (command == "pick-character") {
		System.Type preRunType = null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && preRunType == null; i++) {
			preRunType = loaded[i].GetType("PreRunScript", false);
		}
		if (preRunType == null) {
			return fail(escape, "no-prerun-type", "the game's PreRunScript type is not loaded in this process");
		}
		object preRun = null;
		var instanceProperty = preRunType.GetProperty("instance", staticFlags);
		if (instanceProperty != null) { preRun = instanceProperty.GetValue(null, null); }
		if (preRun == null) {
			var instanceField = preRunType.GetField("instance", staticFlags);
			if (instanceField != null) { preRun = instanceField.GetValue(null); }
		}
		int choice;
		if (!int.TryParse(argument, out choice) || choice < 0 || choice > 2) {
			return fail(escape, "bad-character", "the choice must be 0, 1 or 2");
		}
		var selectedField = preRunType.GetField("characterSelected", staticFlags);
		if (selectedField == null) {
			return fail(escape, "no-character-selected", "PreRunScript.characterSelected was not found");
		}
		if (preRun != null) {
			var selectCharacter = findMethodWith(preRun, "SelectCharacter", 1);
			if (selectCharacter != null) {
				try { selectCharacter.Invoke(preRun, new object[] { choice }); }
				catch (System.Exception exception) { return fail(escape, "pick-character-failed", unwrap(exception)); }
			}
			else {
				selectedField.SetValue(null, choice);
			}
		}
		else {
			selectedField.SetValue(null, choice);
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "selected", ((int)selectedField.GetValue(null)).ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "instance", preRun != null ? "true" : "false");
		return finish(fields);
	}

	if (command == "select-character") {
		System.Type preRunType = null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && preRunType == null; i++) {
			preRunType = loaded[i].GetType("PreRunScript", false);
		}
		if (preRunType == null) {
			return fail(escape, "no-prerun-type", "the game's PreRunScript type is not loaded in this process");
		}
		object preRun = null;
		var instanceProperty = preRunType.GetProperty("instance", staticFlags);
		if (instanceProperty != null) { preRun = instanceProperty.GetValue(null, null); }
		if (preRun == null) {
			var instanceField = preRunType.GetField("instance", staticFlags);
			if (instanceField != null) { preRun = instanceField.GetValue(null); }
		}
		if (preRun == null) {
			return fail(escape, "no-prerun-instance", "the game's start screen is not loaded in this client yet");
		}
		int choice;
		if (!int.TryParse(argument, out choice) || choice < 0 || choice > 2) {
			return fail(escape, "bad-character", "the choice must be 0, 1 or 2");
		}
		var selectCharacter = findMethodWith(preRun, "SelectCharacter", 1);
		if (selectCharacter == null) { return fail(escape, "no-select-character", "PreRunScript.SelectCharacter was not found"); }
		try { selectCharacter.Invoke(preRun, new object[] { choice }); }
		catch (System.Exception exception) { return fail(escape, "select-character-failed", unwrap(exception)); }
		var startRun = findMethodWith(preRun, "StartRun", 0);
		if (startRun == null) { return fail(escape, "no-start-run", "PreRunScript.StartRun was not found"); }
		try { startRun.Invoke(preRun, null); }
		catch (System.Exception exception) { return fail(escape, "start-run-failed", unwrap(exception)); }
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "character", choice.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "inWorld", presence != null && presence.IsInWorldOrGenerating ? "true" : "false");
		return finish(fields);
	}

	if (command == "continue-run") {
		System.Type preRunType = null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && preRunType == null; i++) {
			preRunType = loaded[i].GetType("PreRunScript", false);
		}
		if (preRunType == null) {
			return fail(escape, "no-prerun-type", "the game's PreRunScript type is not loaded in this process");
		}
		object preRun = null;
		var instanceProperty = preRunType.GetProperty("instance", staticFlags);
		if (instanceProperty != null) { preRun = instanceProperty.GetValue(null, null); }
		if (preRun == null) {
			var instanceField = preRunType.GetField("instance", staticFlags);
			if (instanceField != null) { preRun = instanceField.GetValue(null); }
		}
		if (preRun == null) {
			return fail(escape, "no-prerun-instance", "the game's start screen is not loaded in this client yet");
		}

		// The pre-click facts the acceptance row needs: whether the Continue entry is offered and
		// what the game's own label reads. Reading them is the same reflection walk as the click.
		var loadButton = findField(preRun, "loadButton");
		var buttonOffered = loadButton != null;
		var buttonInteractable = false;
		if (loadButton != null) {
			var interactable = findProperty(loadButton, "interactable");
			buttonInteractable = interactable != null && System.Convert.ToBoolean(interactable);
		}
		var saveTimeText = findField(preRun, "saveTimeText");
		var buttonLabel = saveTimeText == null ? "" : System.Convert.ToString(findProperty(saveTimeText, "text"));

		if (!buttonInteractable) { return fail(escape, "continue-disabled", "the native Continue button is unavailable"); }
		var onClick = findProperty(loadButton, "onClick");
		var click = onClick == null ? null : findMethodWith(onClick, "Invoke", 0);
		if (click == null) { return fail(escape, "no-continue-click", "the native Continue button has no click event"); }
		try { click.Invoke(onClick, null); }
		catch (System.Exception exception) { return fail(escape, "continue-failed", unwrap(exception)); }
		var saveType = preRunType.Assembly.GetType("SaveSystem", true);
		var selectedPath = System.Convert.ToString(saveType.GetField("runToLoad", staticFlags).GetValue(null));
		var continuing = System.Convert.ToBoolean(saveType.GetField("loadedRun", staticFlags).GetValue(null));
		if (!continuing || !string.IsNullOrEmpty(selectedPath)) {
			return fail(escape, "continue-state", "Continue must start a CUO restore without selecting a single-player file");
		}
		if (argument == "check-character-lock") {
			// Attempt the portrait change in the click's own frame, before the menu can unload.
			var field = preRunType.GetField("characterSelected", staticFlags);
			var choice = (int)field.GetValue(null);
			findMethodWith(preRun, "SelectCharacter", 1).Invoke(preRun, new object[] { choice == 0 ? 1 : 0 });
			if ((int)field.GetValue(null) != choice) { return fail(escape, "character-changed", "a portrait replaced the loading character"); }
			putRaw(fields, escape, "lockedCharacter", choice.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
		putRaw(fields, escape, "nativeFileSelected", "false");
		putRaw(fields, escape, "loadedRun", "true");
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "buttonOffered", buttonOffered ? "true" : "false");
		putRaw(fields, escape, "buttonInteractable", buttonInteractable ? "true" : "false");
		putText(fields, escape, "buttonLabel", buttonLabel ?? "");
		putRaw(fields, escape, "called", "true");
		putRaw(fields, escape, "inWorld", presence != null && presence.IsInWorldOrGenerating ? "true" : "false");
		putRaw(fields, escape, "gateWaiting", gate != null && gate.IsWaitingForReady ? "true" : "false");
		return finish(fields);
	}

	if (command == "leave-world") {
		System.Type cameraType = null;
		var loadedAssemblies = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loadedAssemblies.Length && cameraType == null; i++) {
			cameraType = loadedAssemblies[i].GetType("PlayerCamera", false);
		}
		if (cameraType == null) {
			return fail(escape, "no-playercamera-type", "the game's PlayerCamera type is not loaded in this process");
		}
		object camera = null;
		var mainField = cameraType.GetField("main", staticFlags);
		if (mainField != null) { camera = mainField.GetValue(null); }
		if (camera == null) {
			var mainProperty = cameraType.GetProperty("main", staticFlags);
			if (mainProperty != null) { camera = mainProperty.GetValue(null, null); }
		}
		if (camera == null) {
			return fail(escape, "no-playercamera", "PlayerCamera.main is not set in this client");
		}
		var toMainMenu = findMethodWith(camera, "ToMainMenu", 0);
		if (toMainMenu == null) { return fail(escape, "no-to-main-menu", "PlayerCamera.ToMainMenu was not found"); }
		try { toMainMenu.Invoke(camera, null); }
		catch (System.Exception exception) { return fail(escape, "leave-failed", unwrap(exception)); }
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "called", "true");
		putRaw(fields, escape, "inWorld", presence != null && presence.IsInWorldOrGenerating ? "true" : "false");
		return finish(fields);
	}

	if (command == "leave-world-intent") {
		// A member's own leave is a CUO intent, not a bare scene load: PlayerCamera.ToMainMenu alone
		// never tells the run coordinator that the world is over, so it can keep reporting in-world
		// after the menu is visible. This path calls the product's own leave coordinator, which records
		// the intent and lets the frame-end seam take the scene load.
		if (services == null || session == null) {
			return fail(escape, "no-session", "the CUO session is not available in this process");
		}
		System.Type bridgeType = null;
		var candidateAssemblies = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < candidateAssemblies.Length && bridgeType == null; i++) {
			bridgeType = candidateAssemblies[i].GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge", false);
		}
		if (bridgeType == null) {
			return fail(escape, "no-patch-bridge", "PatchBridge is not loaded in this process");
		}
		var implProperty = bridgeType.GetProperty("Impl", staticFlags);
		if (implProperty == null) {
			return fail(escape, "no-patch-bridge-impl", "PatchBridge.Impl was not found");
		}
		var bridge = implProperty.GetValue(null);
		if (bridge == null) {
			return fail(escape, "no-patch-bridge-bound", "PatchBridge.Impl is not bound in this process");
		}
		var tryDefer = findMethodWith(bridge, "TryDeferMenuReturn", 1);
		if (tryDefer == null) {
			return fail(escape, "no-menu-return-defer", "IPatchBridge.TryDeferMenuReturn(bool) was not found");
		}
		bool deferred;
		try {
			deferred = (bool)tryDefer.Invoke(bridge, new object[] { true });
		}
		catch (System.Exception exception) {
			return fail(escape, "leave-intent-failed", unwrap(exception));
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "deferred", deferred ? "true" : "false");
		return finish(fields);
	}

	if (command == "console") {
		if (services == null) {
			return fail(escape, "no-services", "the CUO container is not available in this process");
		}
		var console = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
		if (console == null) {
			return fail(escape, "no-console", "the command console service is not available in this process");
		}
		bool applied;
		try { applied = console.TryExecute(text); }
		catch (System.Exception exception) { return fail(escape, "console-failed", unwrap(exception)); }
		var lines = console.Lines;
		var last = lines.Count == 0 ? null : lines[lines.Count - 1];
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "applied", applied ? "true" : "false");
		putText(fields, escape, "lastLine", last == null ? "" : last.Text);
		putText(fields, escape, "lastKey", last == null ? "" : last.Key);
		var lineArgs = new System.Collections.Generic.List<string>();
		if (last != null && last.Args != null) { lineArgs.AddRange(last.Args); }
		putRaw(fields, escape, "lastArgs", quoteList(escape, lineArgs));
		return finish(fields);
	}

	if (command == "console-ui") {
		// The console the PLAYER sees: the overlay's own open path, the overlay's own input session, and the live suggestion list
		// the overlay draws. Opening it through OnlineUiOverlay.OpenCommandConsole is what the `/` key handler calls, so a batch
		// reads the same surface a player does instead of the service behind it (the `console` command's path).
		if (overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the CUO Online UI is not reachable in this process");
		}
		var openCommandConsole = findMethodWith(overlay, "OpenCommandConsole", 1);
		if (openCommandConsole == null) { return fail(escape, "no-console-ui", "OnlineUiOverlay.OpenCommandConsole was not found"); }
		var commandOverlay = findField(overlay, "_commandOverlay");
		var inputSession = findField(commandOverlay, "_session");
		if (commandOverlay == null || inputSession == null) { return fail(escape, "no-console-ui", "the console overlay or its input session was not found"); }
		var isOpen = findProperty(commandOverlay, "IsOpen");
		if (!(isOpen is bool open && open)) {
			openCommandConsole.Invoke(overlay, new object[] { false });
		}
		var insertText = findMethodWith(inputSession, "InsertText", 1);
		var selectAll = findMethodWith(inputSession, "SelectAll", 0);
		if (text != null && text.Length > 0) {
			if (insertText == null || selectAll == null) { return fail(escape, "no-console-ui", "ConsoleInputSession.InsertText or SelectAll was not found"); }
			// The opener pre-fills the command prefix, so the field is selected before the text is typed: the driver types what the
			// player would SEE, not a second copy of the prefix appended to the first.
			selectAll.Invoke(inputSession, null);
			insertText.Invoke(inputSession, new object[] { text });
		}
		var input = findProperty(inputSession, "Input") as string;
		var suggestions = findProperty(inputSession, "LiveSuggestions") as System.Collections.IEnumerable;
		var suggestionTexts = new System.Collections.Generic.List<string>();
		if (suggestions != null) {
			foreach (var suggestion in suggestions) {
				var suggestionText = findProperty(suggestion, "Text") as string;
				suggestionTexts.Add(suggestionText ?? "");
			}
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "opened", (findProperty(commandOverlay, "IsOpen") is bool nowOpen && nowOpen) ? "true" : "false");
		putText(fields, escape, "input", input ?? "");
		putRaw(fields, escape, "suggestions", suggestionTexts.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putText(fields, escape, "lastSuggestion", suggestionTexts.Count == 0 ? "" : suggestionTexts[suggestionTexts.Count - 1]);
		putText(fields, escape, "suggestionList", string.Join("|", suggestionTexts.ToArray()));
		return finish(fields);
	}

	if (command == "console-enter") {
		// Exercise the overlay's real Enter handler inside the owned client. This avoids activating a background game window
		// while still covering the same IMGUI KeyDown route, single-frame ownership check, submission and close transition.
		if (overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the CUO Online UI is not reachable in this process");
		}
		var enterOverlay = findField(overlay, "_commandOverlay");
		var enterSession = findField(enterOverlay, "_session");
		if (enterOverlay == null || enterSession == null) { return fail(escape, "no-console-ui", "the console overlay or its input session was not found"); }
		var isOpen = findProperty(enterOverlay, "IsOpen");
		if (!(isOpen is bool open && open)) { return fail(escape, "console-not-open", "open the console and stage its input before Enter"); }
		System.Type commandControlType = null;
		for (var i = 0; i < assemblies.Length && commandControlType == null; i++) { try { commandControlType = assemblies[i].GetType("CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl", false); } catch { commandControlType = null; } }
		var commandControl = services == null || commandControlType == null ? null : services.GetService(commandControlType);
		if (commandControl == null) { return fail(escape, "no-console-service", "the command output service was not found"); }
		var handleKey = findMethodWith(enterOverlay, "HandleKey", 1);
		if (handleKey == null) { return fail(escape, "no-console-handler", "CommandConsoleOverlay.HandleKey was not found"); }
		var inputBefore = findProperty(enterSession, "Input") as string ?? "";
		var outputLines = findProperty(commandControl, "Lines");
		var linesBefore = System.Convert.ToInt32(findProperty(outputLines, "Count"), System.Globalization.CultureInfo.InvariantCulture);
		System.Type eventType = null;
		System.Type eventKindType = null;
		System.Type keyCodeType = null;
		for (var i = 0; i < assemblies.Length && (eventType == null || eventKindType == null || keyCodeType == null); i++) {
			try {
				if (eventType == null) { eventType = assemblies[i].GetType("UnityEngine.Event", false); }
				if (eventKindType == null) { eventKindType = assemblies[i].GetType("UnityEngine.EventType", false); }
				if (keyCodeType == null) { keyCodeType = assemblies[i].GetType("UnityEngine.KeyCode", false); }
			} catch { }
		}
		if (eventType == null || eventKindType == null || keyCodeType == null) { return fail(escape, "no-console-event", "Unity IMGUI keyboard event types were not found"); }
		var enterEvent = System.Activator.CreateInstance(eventType);
		eventType.GetProperty("type").SetValue(enterEvent, System.Enum.Parse(eventKindType, "KeyDown"), null);
		eventType.GetProperty("keyCode").SetValue(enterEvent, System.Enum.Parse(keyCodeType, "Return"), null);
		var handled = handleKey.Invoke(enterOverlay, new object[] { enterEvent }) is bool consumed && consumed;
		var linesAfter = System.Convert.ToInt32(findProperty(outputLines, "Count"), System.Globalization.CultureInfo.InvariantCulture);
		var lineList = outputLines as System.Collections.IList;
		var lastLine = linesAfter == 0 || lineList == null ? null : lineList[linesAfter - 1];
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putText(fields, escape, "input", inputBefore);
		putRaw(fields, escape, "handled", handled ? "true" : "false");
		putRaw(fields, escape, "openAfter", findProperty(enterOverlay, "IsOpen") is bool openAfter && openAfter ? "true" : "false");
		putRaw(fields, escape, "linesBefore", linesBefore.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "linesAfter", linesAfter.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putText(fields, escape, "lastLine", lastLine == null ? "" : (findProperty(lastLine, "Text") as string) ?? "");
		putText(fields, escape, "lastKey", lastLine == null ? "" : (findProperty(lastLine, "Key") as string) ?? "");
		return finish(fields);
	}

	if (command == "console-state") {
		// Read the next-frame state after Enter so the check covers both the closed prompt and the adapter's released modal input guard.
		if (overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the CUO Online UI is not reachable in this process");
		}
		var commandOverlay = findField(overlay, "_commandOverlay");
		var isOpen = findProperty(commandOverlay, "IsOpen");
		System.Type adapterType = null;
		for (var i = 0; i < assemblies.Length && adapterType == null; i++) { try { adapterType = assemblies[i].GetType("CasualtiesUnknownOnline.GameAdapter.GameAdapter", false); } catch { adapterType = null; } }
		var adapter = services == null || adapterType == null ? null : services.GetService(adapterType);
		var bridge = findField(adapter, "_bridge");
		if (commandOverlay == null || bridge == null) { return fail(escape, "no-console-state", "the command overlay or adapter bridge was not found"); }
		putRaw(fields, escape, "ok", "true");
		putRaw(fields, escape, "consoleOpen", isOpen is bool consoleOpen && consoleOpen ? "true" : "false");
		putRaw(fields, escape, "modalInputBlocked", findProperty(bridge, "IsOnlineUiModalOpen") is bool modal && modal ? "true" : "false");
		return finish(fields);
	}

	if (command == "console-accept") {
		// The ACCEPT path a click on a suggestion button runs: ConsoleInputSession.AcceptSuggestion with the first entry of the list the
		// overlay is drawing, reported with the field it left behind so a batch reads the canonical id that was inserted.
		if (overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the CUO Online UI is not reachable in this process");
		}
		var commandOverlay = findField(overlay, "_commandOverlay");
		var inputSession = findField(commandOverlay, "_session");
		if (commandOverlay == null || inputSession == null) { return fail(escape, "no-console-ui", "the console overlay or its input session was not found"); }
		var acceptSuggestion = findMethodWith(inputSession, "AcceptSuggestion", 1);
		if (acceptSuggestion == null) { return fail(escape, "no-console-ui", "ConsoleInputSession.AcceptSuggestion was not found"); }
		if (argument == "tab") {
			// The Tab binding the player uses: ConsoleInputSession.CycleCompletion, the same candidate list one cycle at a time.
			var cycle = findMethodWith(inputSession, "CycleCompletion", 0);
			if (cycle == null) { return fail(escape, "no-console-ui", "ConsoleInputSession.CycleCompletion was not found"); }
			var cycled = cycle.Invoke(inputSession, null);
			putRaw(fields, escape, "ok", "true");
			putText(fields, escape, "command", command);
			putText(fields, escape, "accepted", cycled is bool did && did ? "tab" : "");
			putText(fields, escape, "input", (findProperty(inputSession, "Input") as string) ?? "");
			putRaw(fields, escape, "suggestions", "0");
			putText(fields, escape, "suggestionList", "");
			return finish(fields);
		}
		var live = findProperty(inputSession, "LiveSuggestions") as System.Collections.IEnumerable;
		object first = null;
		if (live != null) {
			foreach (var suggestion in live) { first = suggestion; break; }
		}
		if (first == null) { return fail(escape, "no-suggestion", "the console has no live suggestion to accept"); }
		var acceptedText = findProperty(first, "Text") as string;
		acceptSuggestion.Invoke(inputSession, new object[] { first });
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putText(fields, escape, "accepted", acceptedText ?? "");
		putText(fields, escape, "input", (findProperty(inputSession, "Input") as string) ?? "");
		putRaw(fields, escape, "suggestions", "0");
		putText(fields, escape, "suggestionList", "");
		return finish(fields);
	}

	if (command == "console-arrow") {
		// The arrow bindings the player uses (user direction 2026-10-30: the arrows move the LIST while one is drawn, and reach the command history only when it is
		// not). ConsoleInputSession.MoveSelection is the same call the overlay's key switch makes, so a batch can judge the row from a frame instead of by hand.
		if (overlay == null) {
			return fail(escape, "no-cuo-online-ui", "the CUO Online UI is not reachable in this process");
		}
		var arrowOverlay = findField(overlay, "_commandOverlay");
		var arrowSession = findField(arrowOverlay, "_session");
		if (arrowOverlay == null || arrowSession == null) { return fail(escape, "no-console-ui", "the console overlay or its input session was not found"); }
		var move = findMethodWith(arrowSession, "MoveSelection", 1);
		if (move == null) { return fail(escape, "no-console-ui", "ConsoleInputSession.MoveSelection was not found"); }
		var delta = argument == "up" ? -1 : 1;
		move.Invoke(arrowSession, new object[] { delta });
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putText(fields, escape, "accepted", argument ?? "");
		putText(fields, escape, "input", (findProperty(arrowSession, "Input") as string) ?? "");
		return finish(fields);
	}

	if (command == "quit") {
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "command", command);
		putRaw(fields, escape, "quitting", "true");
		UnityEngine.Application.Quit();
		return finish(fields);
	}

	if (command == "pid") {
		// The suite owns the clients it launches; a game whose main thread is stuck (a world that
		// never finishes generating) ignores Application.Quit, and the suite can only reclaim it by
		// its own pid. The value is the game process, not the socket's thread.
		putRaw(fields, escape, "ok", "true");
		putRaw(fields, escape, "pid", System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
		return finish(fields);
	}

	if (command == "log-path") {
		// The suite watches this file instead of asking the game to sleep until a line appears.
		var pathOnly = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "logs", "latest.log");
		if (!System.IO.File.Exists(pathOnly)) {
			pathOnly = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "LogOutput.log");
		}
		putRaw(fields, escape, "ok", "true");
		putText(fields, escape, "path", pathOnly);
		return finish(fields);
	}

	if (command == "minigame-frames") {
		// The minigame's own per-frame hand state, which a single reading cannot give: `started` is
		// the start edge the game latches, `holding` the wrap, `handAngle` where the hand sits. The
		// bandage row held the attack for 34 s and read `handStarted: false` at the end, so the frame
		// history is what says whether the edge ever fired (measured 2026-11-26).
		var recorder = (System.Type)null;
		var loaded = System.AppDomain.CurrentDomain.GetAssemblies();
		for (var i = 0; i < loaded.Length && recorder == null; i++) {
			try { recorder = loaded[i].GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.MinigameFrameRecorder", false); } catch { recorder = null; }
		}
		if (recorder == null) {
			putText(fields, escape, "ok", "false");
			putText(fields, escape, "error", "the acceptance assembly is not loaded on this side");
			return finish(fields);
		}
		const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
		if (argument == "clear") {
			recorder.GetMethod("Clear", any)?.Invoke(null, null);
			putText(fields, escape, "ok", "true");
			putText(fields, escape, "cleared", "true");
			return finish(fields);
		}
		var frames = recorder.GetMethod("Read", any)?.Invoke(null, null) as string ?? "";
		putText(fields, escape, "ok", "true");
		putText(fields, escape, "frames", frames);
		return finish(fields);
	}

	if (command == "log-tail") {
		// The last lines of THIS client's own BepInEx log that contain ARGUMENT: the suite judges the
		// target's side of a relayed effect from the target's own file, not from the host's answer.
		// `text` is the number of matching lines to return (default 3). A client that never wrote a
		// log answers no-log by name rather than an empty list.
		var logPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "logs", "latest.log");
		if (!System.IO.File.Exists(logPath)) {
			logPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "LogOutput.log");
		}
		if (!System.IO.File.Exists(logPath)) {
			putText(fields, escape, "ok", "false");
			putText(fields, escape, "error", "no-log");
			putText(fields, escape, "path", logPath);
			return finish(fields);
		}

		var wanted = 3;
		int.TryParse(text, out wanted);
		if (wanted < 1) { wanted = 3; }

		var matched = new System.Collections.Generic.List<string>();
		using (var stream = new System.IO.FileStream(logPath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
		using (var reader = new System.IO.StreamReader(stream)) {
			string line;
			while ((line = reader.ReadLine()) != null) {
				if (argument.Length > 0 && line.IndexOf(argument, System.StringComparison.Ordinal) < 0) { continue; }
				matched.Add(line);
				// The suite asks for a failure's own window, and 200 lines is shorter than one row's
				// output once a client is streaming item traces (measured 2026-11-26: run-settings failed
				// on a member-side NullReferenceException that had already been pushed out of a 200-line
				// tail before the row ended). Keep the whole file's worth of matches instead.
				if (matched.Count > 5000) { matched.RemoveAt(0); }
			}
		}

		putText(fields, escape, "ok", "true");
		putText(fields, escape, "count", matched.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
		var from = matched.Count > wanted ? matched.Count - wanted : 0;
		for (var i = from; i < matched.Count; i++) {
			putText(fields, escape, "line" + (i - from).ToString(System.Globalization.CultureInfo.InvariantCulture), matched[i]);
		}

		return finish(fields);
	}

	if (command == "log-offset") {
		// The byte offset the suite marks before a case: every warning/error after this point is
		// caused by that case. A missing log is an error, not a zero mark — a case must not pass
		// because its log was never found.
		var offsetPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "LogOutput.log");
		if (!System.IO.File.Exists(offsetPath)) {
			putText(fields, escape, "ok", "false");
			putText(fields, escape, "error", "no-log");
			putText(fields, escape, "path", offsetPath);
			return finish(fields);
		}

		putRaw(fields, escape, "ok", "true");
		putRaw(fields, escape, "offset", new System.IO.FileInfo(offsetPath).Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
		return finish(fields);
	}

	if (command == "log-since") {
		// Count the WARN/ERROR lines THIS client wrote after the byte offset in TEXT. The suite gates
		// every case on these counts: an unexplained error is a failed case even when its other
		// readings passed. The first line of each kind is returned so the failure names its cause.
		var sincePath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "LogOutput.log");
		if (!System.IO.File.Exists(sincePath)) {
			putText(fields, escape, "ok", "false");
			putText(fields, escape, "error", "no-log");
			putText(fields, escape, "path", sincePath);
			return finish(fields);
		}

		long since = 0L;
		var validMark = long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out since);
		var warnings = 0;
		var errors = 0;
		var firstWarning = "";
		var firstError = "";
		var secondError = "";
		// The stack under the first error is what says which line threw: the marker line alone reads
		// "NullReferenceException: Object reference not set to an instance of an object" and names nothing
		// (measured 2026-11-26, `.acceptance/budget-1` run-settings: six errors, a bare NRE on the member).
		var errorDetail = new System.Text.StringBuilder();
		var collecting = false;
		var detailLines = 0;
		using (var sinceStream = new System.IO.FileStream(sincePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
		using (var sinceReader = new System.IO.StreamReader(sinceStream)) {
			if (!validMark || since < 0L || since > sinceStream.Length) {
				putText(fields, escape, "ok", "false");
				putText(fields, escape, "error", "invalid-log-mark");
				return finish(fields);
			}
			sinceStream.Seek(since, System.IO.SeekOrigin.Begin);
			string sinceLine;
			while ((sinceLine = sinceReader.ReadLine()) != null) {
				if (sinceLine.StartsWith("[Warning", System.StringComparison.Ordinal)) {
					warnings++;
					if (firstWarning.Length == 0) { firstWarning = sinceLine; }
				} else if (sinceLine.StartsWith("[Error", System.StringComparison.Ordinal)
					|| sinceLine.StartsWith("[Fatal", System.StringComparison.Ordinal)) {
					errors++;
					if (errors == 2) { secondError = sinceLine; }
					if (firstError.Length == 0) {
						firstError = sinceLine;
						collecting = true;
						detailLines = 0;
					} else {
						collecting = false;
					}
				} else if (collecting) {
					if (sinceLine.StartsWith("[", System.StringComparison.Ordinal) || detailLines >= 8) {
						collecting = false;
					} else {
						errorDetail.Append('\n').Append(sinceLine);
						detailLines++;
					}
				}
			}
		}
		if (errorDetail.Length > 0) { firstError += errorDetail.ToString(); }

		putRaw(fields, escape, "ok", "true");
		putRaw(fields, escape, "warnings", warnings.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putRaw(fields, escape, "errors", errors.ToString(System.Globalization.CultureInfo.InvariantCulture));
		putText(fields, escape, "firstWarning", firstWarning);
		putText(fields, escape, "firstError", firstError);
		putText(fields, escape, "secondError", secondError);
		return finish(fields);
	}

	return fail(escape, "unknown-command", command);
})())

