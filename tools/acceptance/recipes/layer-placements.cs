// recipe: layer-placements
// args: none
// serves: layer-modifiers
// Inspect actual world copies independently of the active flags.
((System.Func<string>)(() => {
	int barrels = 0, crawlers = 0, medicine = 0, ore = 0;
	foreach (var t in UnityEngine.Object.FindObjectsOfType<UnityEngine.Transform>()) {
		if (t.name.StartsWith("radbarrel")) barrels++;
		if (t.name.StartsWith("shadecrawler")) crawlers++;
		if (t.name.StartsWith("antirad")) medicine++;
	}
	var blocks = (ushort[,])typeof(WorldGeneration).GetField("worldBlocks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(WorldGeneration.world);
	for (var i = 0; i < blocks.GetLength(0); i++) {
		for (var j = 0; j < blocks.GetLength(1); j++) {
			if (blocks[i, j] == 34 || blocks[i, j] == 35) ore++;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, barrels, crawlers, medicine, ore });
}))()
