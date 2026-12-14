// recipe: ground-census
// args: none
// serves: machine-continue, layer-arrival
// returns: ok, ready, count, missing, duplicate, unknown, fingerprint
// Compare the live ground with the kernel by identity. Physics can move items between reads.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null || world.generatingWorld) return "{\"ok\":true,\"ready\":false}";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var expected = new System.Collections.Generic.SortedDictionary<ulong, string>();
	foreach (var row in kernel.QueryItems().Values) {
		if (row.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.World)
			expected.Add(row.Identity.InstanceId, row.Identity.DefinitionId);
	}
	var sync = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.ItemWorldSync, CasualtiesUnknownOnline.GameAdapter", true);
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var ground = (System.Func<Item, bool>)sync.GetMethod("IsStandaloneWorldItem", flags).CreateDelegate(typeof(System.Func<Item, bool>));
	var display = (System.Func<Item, bool>)sync.GetMethod("IsDisplayProxy", flags).CreateDelegate(typeof(System.Func<Item, bool>));
	var matched = new System.Collections.Generic.HashSet<ulong>();
	var unknown = 0;
	var duplicate = 0;
	foreach (var item in Item.allItems) {
		if (item == null || !ground(item) || display(item)) continue;
		var tag = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		string definition;
		if (tag == null || !expected.TryGetValue(tag.Id, out definition) || item.id != definition) unknown++;
		else if (!matched.Add(tag.Id)) duplicate++;
	}
	var hash = 14695981039346656037UL;
	foreach (var row in expected) {
		hash = unchecked((hash ^ row.Key) * 1099511628211UL);
		foreach (var ch in row.Value) hash = unchecked((hash ^ ch) * 1099511628211UL);
	}
	return "{\"ok\":true,\"ready\":true,\"count\":" + expected.Count + ",\"missing\":" + (expected.Count - matched.Count)
		+ ",\"duplicate\":" + duplicate + ",\"unknown\":" + unknown + ",\"fingerprint\":\"" + hash.ToString("X16") + "\"}";
}))()
