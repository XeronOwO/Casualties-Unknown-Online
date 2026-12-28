// recipe: mod-startup
// args: none
// serves: mod-startup
// returns: ok, ready, active, recursive, pinyin
((System.Func<string>)(() => {
	var type = typeof(CasualtiesUnknownOnline.Runtime.Session.Mods.IModsControl);
	var mods = (CasualtiesUnknownOnline.Runtime.Session.Mods.IModsControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(type);
	var active = new System.Collections.Generic.List<string>();
	foreach (var mod in mods.CurrentModManifests) active.Add(mod.Id);
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, ready = mods.IsDiscoveryComplete, active,
		recursive = HarmonyLib.Harmony.HasAnyPatches("CasualtiesUnknownOnline.RecursiveCrafting"),
		pinyin = HarmonyLib.Harmony.HasAnyPatches("CasualtiesUnknownOnline.PinyinSearch")
	});
}))()
