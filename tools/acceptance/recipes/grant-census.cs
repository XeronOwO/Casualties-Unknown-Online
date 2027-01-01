// recipe: grant-census
// args: id=s member=s
// serves: command-give, craft-commands
// Read every matching kernel ID, each local hand or bag root and standalone world copies.
((System.Func<string>)(() => {
	var definition = {{s:id}};
	var body = PlayerCamera.main.body;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var console = (CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl));
	var sync = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.ItemWorldSync, CasualtiesUnknownOnline.GameAdapter", true);
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var ground = (System.Func<Item, bool>)sync.GetMethod("IsStandaloneWorldItem", flags).CreateDelegate(typeof(System.Func<Item, bool>));
	var display = (System.Func<Item, bool>)sync.GetMethod("IsDisplayProxy", flags).CreateDelegate(typeof(System.Func<Item, bool>));
	var member = System.Convert.ToUInt64({{s:member}});
	var store = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore));
	var remote = store.GetSavedCharacter(member);
	var empty = remote != null && remote.HandSlots.Count > 0;
	if (remote != null) {
		foreach (var row in remote.Items) if (row.SlotIndex >= 0) empty = false;
	}
	var usable = 0;
	var ids = new System.Collections.Generic.List<string>();
	var held = new System.Collections.Generic.List<string>();
	var loose = new System.Collections.Generic.List<string>();
	var mine = new System.Collections.Generic.List<string>();
	var nearby = new System.Collections.Generic.List<string>();
	var label = Item.GlobalItems.TryGetValue(definition, out var template) ? template.fullName : "";
	foreach (var row in kernel.QueryItems().Values) {
		if (row.Identity.DefinitionId != definition) continue;
		ids.Add(row.Identity.InstanceId.ToString("X"));
		if (row.Location.Kind.ToString() == "Carried" && row.Location.Owner.Value == session.LocalSteamId) mine.Add(row.Identity.InstanceId.ToString("X"));
	}
	for (int slot = 0; slot < body.slots.Length; slot++) {
		if (template == null || !template.onlyHoldInHands || body.slots[slot].isHand) usable++;
		var item = body.GetItem(slot);
		if (item == null || item.id != definition) continue;
		var tag = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		held.Add(tag == null ? "missing" : tag.Id.ToString("X"));
	}
	foreach (var item in Item.allItems) {
		if (item == null || item.id != definition || !ground(item) || display(item)) continue;
		var tag = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		var id = tag == null ? "missing" : tag.Id.ToString("X");
		loose.Add(id);
		if (Vector2.Distance(body.transform.position, item.transform.position) < 6f) nearby.Add(id);
	}
	var last = "";
	for (var i = console.Lines.Count - 1; i >= 0; i--) {
		var line = console.Lines[i];
		if (line.Key != null && line.Key.StartsWith("give.answer.") && line.Args != null && line.Args.Count > 0 && line.Args[0] == label) {
			last = line.Text;
			break;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ids, mine, held, loose, nearby, empty, slots = usable, label, localized = !string.IsNullOrEmpty(label) && last.Contains(label) });
}))()
