// recipe: remote-body-count
// args: mode=s
// serves: 1.0-regression-sweep (the removal case)
// returns: ok, mode, bodyTotal, remoteBodies, remoteNames, members, inWorld, awaitingEntry, error
//
// Counts the player bodies in the scene that are not the camera's own. The displayed body of a
// remote player is an instance of the game's own body type, and the clone marker `remote-clone-probe`
// looks for (`RemoteCloneRender`) turned out to sit on cloned items, so this probe counts by type
// instead. The type comes from the local body instance because the recipe compiler does not resolve
// `Body` by name.
//
// Read-only.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	var local = camera.body;
	var bodyType = ((object)local).GetType();
	var bodies = UnityEngine.Object.FindObjectsOfType(bodyType);
	var remote = 0;
	var names = "";
	for (var i = 0; i < bodies.Length; i++)
	{
		var candidate = bodies[i];
		if (candidate == null) { continue; }
		if (object.ReferenceEquals(candidate, (UnityEngine.Object)local)) { continue; }
		remote++;
		if (names.Length > 0) { names += ";"; }
		names += ((UnityEngine.Component)candidate).transform.root.name;
	}

	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
	if (session == null) { return "{\"ok\":false,\"error\":\"no-session\"}"; }
	int members = 0, inWorld = 0, awaitingEntry = 0;
	foreach (var member in session.Members) {
		if (!member.Handshaken || member.SteamId == session.LocalSteamId) continue;
		members++;
		if (member.InWorld) inWorld++;
		if (member.AwaitingWorldEntry) awaitingEntry++;
	}
	return "{\"ok\":true,\"mode\":" + "\"" + mode + "\""
		+ ",\"members\":" + members + ",\"inWorld\":" + inWorld + ",\"awaitingEntry\":" + awaitingEntry
		+ ",\"bodyTotal\":" + bodies.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"remoteBodies\":" + remote.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"remoteNames\":\"" + names + "\"}";
}))()
