// recipe: layer-effects
// args: none
// serves: layer-modifiers
// Observe both the committed water footprint and the live native fields. The fluid simulation continues between reads.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var body = camera.body;
	var world = WorldGeneration.world;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = (CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority));
	var run = kernel.QueryRun();
	int active = 0;
	foreach (var m in LayerModifier.availableModifiers) if (m.active) active |= 1 << m.modifierIndex;
	var alert = camera.alertBack.rectTransform;
	var canvas = camera.alertBack.canvas;
	var point = UnityEngine.RectTransformUtility.WorldToScreenPoint(canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, alert.position);
	int added = 0;
	string footprint = "";
	foreach (var c in run.ModifierChanges) {
		if (c.Water == null) continue;
		foreach (var b in c.Water.Added) for (var bits = (int)b; bits != 0; bits >>= 1) added += bits & 1;
		using (var sha = System.Security.Cryptography.SHA256.Create()) footprint = System.BitConverter.ToString(sha.ComputeHash(c.Water.Added));
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, active, revision = run.ModifierRevision, added, footprint, chipsOff = world.unchippedMode,
		heat = world.temperatureOffset, fog = world.fogAmount, rain = world.forceRain, light = world.specialLightEnable,
		oxygen = body.staminaGainMultiplier, infection = body.infectionChanceMultiplier, quakes = world.allowEarthquakes,
		mood = body.layerModifierHappiness, gravity = UnityEngine.Physics2D.gravity.y,
		y = point.y / UnityEngine.Screen.height, offset = alert.anchoredPosition.y, notice = camera.alertText.text,
		width = UnityEngine.Screen.width, height = UnityEngine.Screen.height, scale = canvas.scaleFactor
	});
}))()
