// recipe: operation-view
// args: mode=s patient=s
// serves: chip-operation
// returns: ok, found, occupied, blocked, paired, arms, torso, laid, distance, headX, headY, medical, inventory, movement, alive, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var subject = {{s:patient}};
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
	var type = System.Type.GetType("CasualtiesCraft.GameBindings, CasualtiesCraft", true);
	var mod = type.GetProperty("Active", flags).GetValue(null);
	var context = (CasualtiesUnknownOnline.Abstractions.IModContext)mod.GetType().GetProperty("Context", flags).GetValue(mod);
	var local = context.Session.LocalSteamId;
	var patient = subject == "host" ? context.Session.HostSteamId : System.Convert.ToUInt64(subject);
	var service = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var interaction = (CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.IPlayerInteractionControl)service.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.IPlayerInteractionControl));
	Body body = local == patient ? camera.body : null;
	if (body == null) {
		foreach (var candidate in UnityEngine.Object.FindObjectsOfType<Body>()) {
			if (context.NativeApi.TryGetPlayerBodyOwner(candidate.GetInstanceID(), out var id) && id == patient) {
				body = candidate;
				break;
			}
		}
	}
	if (body == null) return "{\"ok\":true,\"found\":false}";
	var occupied = false;
	var dist = 999f;
	UnityEngine.MonoBehaviour table = null;
	foreach (var entity in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
		if (entity.id != "asepticoperatingtable_building") continue;
		foreach (var comp in entity.GetComponents<UnityEngine.MonoBehaviour>()) {
			if (comp == null || comp.GetType().Name != "OperatingTable") continue;
			var state = comp.GetType().GetProperty("State", flags).GetValue(comp);
			var owner = (ulong)state.GetType().GetProperty("Patient", flags).GetValue(state);
			var pt = (Vector3)comp.GetType().GetProperty("PatientPosition", flags).GetValue(comp);
			var offset = Vector2.Distance(body.transform.position, pt);
			if (owner == patient || (!occupied && offset < dist)) {
				dist = offset;
				occupied = owner == patient;
				table = comp;
			}
		}
	}
	if (mode == "begin" || mode == "cancel") {
		if (local != patient || table == null) return "{\"ok\":false,\"error\":\"missing-local-table\"}";
		if (mode == "begin") {
			body.handSlot = 0;
			table.GetType().GetMethod("OnUse", flags).Invoke(table, null);
		} else {
			var tables = mod.GetType().GetProperty("Tables", flags).GetValue(mod);
			tables.GetType().GetMethod("RequestUse", flags).Invoke(tables, new object[] {table, "leave"});
		}
	}
	var other = patient;
	if (local == patient) { foreach (var id in context.Session.MemberSteamIds) { if (id != local) { other = id; break; } } }
	if (mode == "mount") {
		interaction.SendPiggybackRequest(other);
		interaction.SendCarryOnBackRequest(other);
		interaction.SendCarryStartRequest(other);
	}
	var ready = table != null && (bool)table.GetType().GetField("_ready", flags).GetValue(table);
	var held = context.GameState.TryGetPlayer(patient, out var stateNow) ? stateNow.Inventory?.HeldItem?.ItemId : null;
	var head = body.limbs[0].transform.position - body.transform.position;
	var paired = interaction.TryGetCarrier(patient, out _) || interaction.TryGetCarried(patient, out _);
	var laid = body.bodyAnimator.GetCurrentAnimatorStateInfo(0).IsName("ExperimentLayDown")
		&& body.armsAnimator.GetCurrentAnimatorStateInfo(0).IsName("ArmsLayDown");
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,found=true,ready,held,occupied,blocked=interaction.CarryBlockedByBuilding(other),paired,
		arms=body.armsAnimator.enabled,torso=body.bodyAnimator.enabled,laid,distance=dist,headX=head.x,headY=head.y,
		medical=camera.woundView.activeSelf,inventory=camera.radialOpen && camera.radialMenu.gameObject.activeSelf,
		movement=!body.forceNoMovement,alive=body.alive});
}))()
