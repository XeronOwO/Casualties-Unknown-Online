// recipe: lifepod-treatment
// args: mode=s
// "seed" stages a controlled local body; only "use" triggers the native button.
((System.Func<string>)(() => {
	var body = PlayerCamera.main.body;
	var button = UnityEngine.Object.FindObjectsOfType<LifepodButton>().FirstOrDefault(b => b.type == 1 && b.controller && b.controller.shower);
	if (!body || !button) return "{\"ok\":false,\"error\":\"no-shower\"}";
	var shower = button.controller.shower;
	var mode = {{s:mode}};
	if (mode == "seed") { body.dirtyness = 80f; body.snowAmount = 0f; foreach (var limb in body.limbs) limb.disinfectionTime = 0f; }
	if (mode == "use") button.OnUse();
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, shower.activated, shower.enabled, limbs = body.limbs.Length,
		body.dirtyness, body.snowAmount, treated = body.limbs.Count(l => l.disinfectionTime > 0f),
		disinfection = body.limbs.Min(l => l.disinfectionTime), x = button.transform.position.x, y = button.transform.position.y });
}))()
