// recipe: lab-lighting
// args: none
// returns: ok, frame, alarm, bright, ambient, background, lamps, actors
// Compare the light and limb materials of both rigs without creating new materials.
((System.Func<string>)(() => {
	var lab = EndLabScript.instance;
	var world = WorldGeneration.world;
	var local = PlayerCamera.main ? PlayerCamera.main.body : null;
	if (!world || !lab || !local) return "{\"ok\":false,\"error\":\"not-in-lab\"}";
	var remote = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
		.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
	var actors = UnityEngine.Object.FindObjectsOfType<Body>().Where(b => b == local || b.GetComponent(remote)).Select(b => new {
		self = b == local, x = b.transform.position.x, b.charType, b.hasFur, b.wetness, b.snowAmount, b.dirtyness,
		limbs = b.limbs.Where(l => l && l.GetComponent<SpriteRenderer>()).Select(l => {
			var r = l.GetComponent<SpriteRenderer>();
			var m = r.sharedMaterial;
			return new {
				l.name, sprite = r.sprite ? r.sprite.name : "", visible = r.isVisible && !r.forceRenderingOff,
				tint = ColorUtility.ToHtmlStringRGBA(r.color), shader = m.shader.name, layer = r.sortingLayerName,
				wet = m.GetFloat("_Wetness"), snow = m.GetFloat("_SnowAmount"), dirt = m.GetFloat("_Dirtyness"),
				blood = m.GetFloat("_BloodOverlay"), pain = m.GetFloat("_Pain")
			};
		}).ToArray()
	}).ToArray();
	var lamps = lab.lights.Where(l => l).Select(l => {
		var light = l.GetComponent("Light2D") as Behaviour;
		var color = HarmonyLib.Traverse.Create(light).Property("color").GetValue<Color>();
		return new {
			x = l.transform.position.x, active = light && light.isActiveAndEnabled,
			tint = ColorUtility.ToHtmlStringRGBA(l.GetComponent<SpriteRenderer>().color),
			light = ColorUtility.ToHtmlStringRGBA(color)
		};
	}).ToArray();
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = Time.frameCount, alarm = lab.doingEscape, bright = ConsoleScript.instance.fullBright,
		ambient = WorldGeneration.GetRunSettingInt("ambientlight"), background = ColorUtility.ToHtmlStringRGBA(world.GetBackgroundColor()),
		lamps, actors
	});
}))()
