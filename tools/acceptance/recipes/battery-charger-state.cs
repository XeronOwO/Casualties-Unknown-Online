// recipe: battery-charger-state
// args: x=n y=n baseline=s tracked=s
// serves: battery-charger, battery-charger-gift, machine-continue
// returns: ok, ready, slots, joints, jointFailure, charge, sockets, firstTime, players, gifts, giftId, giftOwner, empty, ground, full, kind, owner, held, plays, copies, committed
((System.Func<string>)(() => {
	var pos = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
	var baseline = new System.Collections.Generic.HashSet<string>({{s:baseline}}.Split(','));
	var tracked = ulong.Parse({{s:tracked}});
	BatteryRecharger station = null;
	foreach (var candidate in UnityEngine.Object.FindObjectsOfType<BatteryRecharger>(true)) {
		if ((UnityEngine.Vector2)candidate.transform.position != pos) continue;
		if (station != null) return "{\"ok\":false,\"error\":\"duplicate-charger\"}";
		station = candidate;
	}
	if (station == null) return "{\"ok\":true,\"ready\":false}";
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var items = (Item[])typeof(BatteryRecharger).GetField("items", fields).GetValue(station);
	var links = (UnityEngine.FixedJoint2D[])typeof(BatteryRecharger).GetField("joints", fields).GetValue(station);
	var firstTime = (bool)typeof(BatteryRecharger).GetField("firstTime", fields).GetValue(station);
	if (items == null || links == null) return "{\"ok\":true,\"ready\":false}";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var body = PlayerCamera.main.body;
	var slots = new string[] { "0", "0" };
	var sockets = new string[] { "0", "0" };
	var charge = new float[2];
	var jointFailure = "";
	for (var i = 0; i < 2; i++) {
		if (items[i] == null) { if (links[i] != null) jointFailure += i + ": orphan; "; continue; }
		var identity = items[i].GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		slots[i] = identity == null ? "missing" : identity.Id.ToString();
		charge[i] = items[i].condition;
		if (links[i] == null) { jointFailure += i + ": missing; "; continue; }
		var distance = UnityEngine.Vector2.Distance(links[i].connectedAnchor, station.targets[i].position);
		if (links[i].gameObject != items[i].gameObject || links[i].frequency != 20f || items[i].transform.parent != null || distance > 0.001f)
			jointFailure += i + ": same=" + (links[i].gameObject == items[i].gameObject) + " frequency=" + links[i].frequency
				+ " parent=" + (items[i].transform.parent != null) + " anchor=" + links[i].connectedAnchor.ToString("F5")
				+ " target=" + station.targets[i].position.ToString("F5") + " distance=" + distance + "; ";
	}
	var players = new System.Collections.Generic.List<string>();
	var gifts = 0;
	var giftId = "0";
	var giftOwner = "0";
	var empty = false;
	var ground = false;
	foreach (var row in kernel.QueryItems().Values) {
		var socket = row.Location.Socket;
		if (socket.HasValue && socket.Value.X == pos.x && socket.Value.Y == pos.y) {
			var index = socket.Value.Slot;
			if (sockets[index] != "0") return "{\"ok\":false,\"error\":\"duplicate-socket\"}";
			sockets[index] = row.Identity.InstanceId.ToString();
		}
		if (row.Identity.DefinitionId != "mp3player") continue;
		var key = row.Identity.InstanceId.ToString();
		players.Add(key);
		if (baseline.Contains(key)) continue;
		gifts++;
		giftId = key;
		giftOwner = row.Location.Owner.Value.ToString();
		Item player;
		if (CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(row.Identity.InstanceId, out player)) {
			empty = body.HoldingItem(player) && player.battery != null && !player.battery.hasBattery;
			ground = row.Location.Kind.ToString() == "World" && player.transform.parent == null && player.battery != null && !player.battery.hasBattery;
		}
	}
	var location = kernel.FindItem(tracked);
	var committed = location.HasValue ? location.Value.Data.Condition : 0f;
	var copies = 0;
	if (tracked != 0) foreach (var marker in UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>(true)) {
		if (marker.Id == tracked && marker.GetComponent<Item>() != null) copies++;
	}
	var kind = location.HasValue ? location.Value.Location.Kind.ToString() : "unknown";
	var owner = location.HasValue ? location.Value.Location.Owner.Value.ToString() : "0";
	Item hand;
	var held = CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(tracked, out hand) && body.HoldingItem(hand);
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var plays = (int)recorder.GetMethod("CountAt", flags).Invoke(null, new object[] { "batteryinsert", pos });
	var armed = (bool)recorder.GetProperty("Enabled", flags).GetValue(null, null);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = armed, ready = true, slots, joints = jointFailure.Length == 0, jointFailure, charge, sockets, firstTime,
		players = string.Join(",", players), gifts, giftId, giftOwner, empty, ground, full = body.FirstEmptySlot() == null, kind, owner, held, plays, copies, committed });
}))()
