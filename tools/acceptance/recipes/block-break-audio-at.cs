// recipe: block-break-audio-at
// args: x=n y=n
// returns: ok, plays
//
// Counts native rock sound dispatches at the exact world position used by DamageBlock.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	var cell = new UnityEngine.Vector2Int((int){{n:x}}, (int){{n:y}});
	var type = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	if (type == null) { return "{\"ok\":false,\"error\":\"no-recorder\"}"; }
	var method = type.GetMethod("CountAt", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
	return "{\"ok\":true,\"plays\":" + method.Invoke(null, new object[] { "rock", world.BlockToWorldPos(cell) }) + "}";
}))()
