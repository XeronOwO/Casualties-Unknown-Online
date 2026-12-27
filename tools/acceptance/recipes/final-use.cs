// recipe: final-use
// args: mode=s item=s id=s
// Compare the actual world object and its judged location after native bites.
((System.Func<string>)(() => {
	var body = PlayerCamera.main.body;
	var mode = {{s:mode}};
	var kind = {{s:item}};
	var key = {{s:id}};
	if (mode == "place") {
		var obj = Utils.Create(kind, body.transform.position + new Vector3(1.5f, 0.5f, 0f), 0f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, local = obj.GetInstanceID().ToString() });
	}
	var stamps = UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>(true);
	if (mode == "bind") {
		var stamp = stamps.FirstOrDefault(s => s.gameObject.GetInstanceID().ToString() == key);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, id = stamp == null ? "0" : stamp.Id.ToString() });
	}
	var id = ulong.Parse(key);
	var items = (CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl));
	var copies = stamps.Where(s => s.Id == id && s.GetComponent<Item>() != null && s.GetComponent<Item>().id == kind).ToArray();
	var item = copies.Length == 1 ? copies[0].GetComponent<Item>() : null;
	var gained = 0f;
	if (mode == "bite" || mode == "twice") {
		if (item == null) return "{\"ok\":false,\"error\":\"missing-portion\"}";
		body.hunger = 45f;
		body.UseItem(item);
		if (mode == "twice") body.UseItem(item);
		gained = body.hunger - 45f;
	}
	var row = items.FindJudgedItem(id);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, copies = copies.Length, native = item == null ? -1f : item.condition,
		judged = row.HasValue ? row.Value.Data.Condition : -1f, location = row.HasValue ? row.Value.Location.Kind.ToString() : "missing", gained });
}))()
