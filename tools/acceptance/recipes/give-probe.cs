// recipe: give-probe
// args: mode=s target=s slot=n container=n type=s
// serves: give-item-to-another-player, give-container-sound, drop-mid-transfer
// returns: ok, mode, item, instanceId, target, slot, occupantId, container, localSteamId, error, detail
// `give` selects a carried slot item. `give-world` selects by type, `give-world-id` by instance ID.
// The native ring button or container resolves the destination. A true release answer means the
// intent was sent. The case still needs to read back the receiver and the world for placement.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var targetText = {{s:target}};
	var slot = (int){{n:slot}};
	var containerId = (ulong){{n:container}};
	var wanted = {{s:type}};
	const System.Reflection.BindingFlags anyStatic = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	const System.Reflection.BindingFlags anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	if (services == null) { return "{\"ok\":false,\"error\":\"no-services\"}"; }
	var presentation = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IRemoteInventoryPresentation)) as CasualtiesUnknownOnline.Runtime.GameAdapter.IRemoteInventoryPresentation;
	if (presentation == null) { return "{\"ok\":false,\"error\":\"no-remote-presentation\"}"; }
	var assembly = presentation.GetType().Assembly;
	const string adapter = "CasualtiesUnknownOnline.GameAdapter.";
	var impl = assembly.GetType(adapter + "PatchBridge", true).GetProperty("Impl", anyStatic).GetValue(null);
	if (impl == null) { return "{\"ok\":false,\"error\":\"bridge-not-bound\"}"; }
	var report = impl.GetType().GetMethod("ReportLocalReleaseOntoProxy", anyInstance);
	if (report == null || report.GetParameters().Length != 2 || report.ReturnType != typeof(bool)) { return "{\"ok\":false,\"error\":\"invalid-release-entry\"}"; }
	var local = (ulong)impl.GetType().GetProperty("LocalSteamId", anyInstance).GetValue(impl);
	ulong target;
	ulong.TryParse(targetText, out target);
	if (mode == "probe") {
		return "{\"ok\":true,\"mode\":\"probe\",\"bridge\":\"" + impl.GetType().Name + "\",\"localSteamId\":" + local + ",\"target\":" + target + "}";
	}
	if (target == 0 || target == local || (containerId == 0 ? slot < 0 : slot != -1)) { return "{\"ok\":false,\"error\":\"invalid-destination\"}"; }
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) { return "{\"ok\":false,\"error\":\"no-body\"}"; }
	var idOf = assembly.GetType(adapter + "Items.OperationTrace", true).GetMethod("IdOf", anyStatic);
	Item source = null;
	if (mode == "give") {
		for (var i = 0; i < camera.body.slots.Length; i++) {
			var carried = camera.body.GetItem(i);
			if (carried != null && (ulong)idOf.Invoke(null, new object[] { carried }) != 0) { source = carried; break; }
		}
	} else if (mode == "give-world" || mode == "give-world-id") {
		var requestedId = 0UL;
		if (mode == "give-world-id" && (!ulong.TryParse(wanted, out requestedId) || requestedId == 0)) { return "{\"ok\":false,\"error\":\"invalid-world-item-id\"}"; }
		var standalone = assembly.GetType(adapter + "Items.ItemWorldSync", true).GetMethod("IsStandaloneWorldItem", anyStatic);
		var clone = assembly.GetType(adapter + "Character.RemoteCloneRender", true);
		var items = UnityEngine.Object.FindObjectsOfType<Item>();
		for (var i = 0; i < items.Length; i++) {
			var candidate = items[i];
			if (candidate == null || candidate.GetComponent(clone) != null || (requestedId == 0 && wanted != "any" && candidate.id != wanted)) { continue; }
			var id = (ulong)idOf.Invoke(null, new object[] { candidate });
			if (id == 0 || (requestedId != 0 && id != requestedId) || !(bool)standalone.Invoke(null, new object[] { candidate })) { continue; }
			source = candidate;
			break;
		}
	} else { return "{\"ok\":false,\"error\":\"bad-mode\"}"; }
	if (source == null) { return "{\"ok\":false,\"error\":\"no-item\"}"; }
	var sourceId = (ulong)idOf.Invoke(null, new object[] { source });
	var sourceType = source.id;
	var view = assembly.GetType(adapter + "RemoteBackpackView", true);
	var resolver = assembly.GetType(adapter + "DragGiveTargetResolver", true);
	var alreadyOpen = (bool)view.GetProperty("IsOpen", anyStatic).GetValue(null);
	var ownRing = camera.radialOpen;
	if (alreadyOpen && (ulong)view.GetProperty("FocusedSteamId", anyStatic).GetValue(null) != target) { return "{\"ok\":false,\"error\":\"different-focus\"}"; }
	if (!alreadyOpen && !presentation.OpenRemoteBackpack(target, "acceptance")) { return "{\"ok\":false,\"error\":\"open-refused\"}"; }
	try {
		var remote = view.GetProperty("FocusedBody", anyStatic).GetValue(null) as Body;
		if (remote == null) { return "{\"ok\":false,\"error\":\"no-focused-body\"}"; }
		object hit = null;
		if (containerId != 0) {
			var proxyId = assembly.GetType(adapter + "Patches.RemoteDragProxyQuery", true).GetMethod("InstanceId", anyStatic);
			foreach (var bag in remote.GetComponentsInChildren<Container>(true)) {
				if ((ulong)proxyId.Invoke(null, new object[] { bag.GetComponent<Item>() }) != containerId) { continue; }
				hit = resolver.GetMethod("ContainerHit", anyStatic).Invoke(null, new object[] { source, bag });
				break;
			}
		} else {
			foreach (var button in camera.radialMenu.GetComponentsInChildren<InvButton>(true)) {
				if (button.slot != slot || button.woundView) { continue; }
				hit = resolver.GetMethod("ResolveButton", anyStatic).Invoke(null, new object[] { source, camera, button });
				break;
			}
		}
		if (hit == null) { return "{\"ok\":false,\"error\":\"no-destination\"}"; }
		var occupant = (ulong)hit.GetType().GetProperty("OccupantId", anyInstance).GetValue(hit);
		var bagId = (ulong)hit.GetType().GetProperty("ContainerId", anyInstance).GetValue(hit);
		var sent = (bool)report.Invoke(impl, new object[] { source, hit });
		return "{\"ok\":" + (sent ? "true" : "false,\"error\":\"release-refused\"") + ",\"mode\":\"" + mode + "\",\"item\":\"" + sourceType
			+ "\",\"instanceId\":" + sourceId + ",\"target\":" + target + ",\"slot\":" + slot + ",\"container\":" + bagId
			+ ",\"occupantId\":" + occupant + ",\"localSteamId\":" + local + "}";
	} catch (System.Exception error) {
		var inner = error.InnerException ?? error;
		return "{\"ok\":false,\"error\":\"invoke-failed\",\"detail\":\"" + inner.GetType().Name + ": " + inner.Message.Replace("\"", "'") + "\"}";
	} finally {
		if (!alreadyOpen) {
			view.GetMethod("Close", anyStatic).Invoke(null, null);
			camera.radialOpen = ownRing;
		}
	}
}))()
