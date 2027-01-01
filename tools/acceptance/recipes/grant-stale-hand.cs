// recipe: grant-stale-hand
// args: member=s line=s
// serves: command-give
// Advertise one extra hand on the host for exactly one grant. The receiver is still full.
((System.Func<string>)(() => {
	var member = System.Convert.ToUInt64({{s:member}});
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var store = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore));
	var control = (CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl));
	var data = store.GetSavedCharacter(member);
	if (data == null) return "{\"ok\":false,\"error\":\"missing snapshot\"}";
	var slot = 0;
	while (slot < data.SlotCount && data.HandSlots.Contains(slot)) slot++;
	if (slot >= data.SlotCount) return "{\"ok\":false,\"error\":\"missing spare slot\"}";
	data.HandSlots.Add(slot);
	try {
		var accepted = control.TryExecute({{s:line}});
		var predicted = false;
		foreach (var row in store.GetSavedCharacter(member).Items) {
			if (row.SlotIndex == slot && row.ItemId == "plasmacutter") predicted = true;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, accepted = accepted && predicted, slot });
	}
	finally {
		data.HandSlots.Remove(slot);
		store.GetSavedCharacter(member).HandSlots.Remove(slot);
	}
}))()
