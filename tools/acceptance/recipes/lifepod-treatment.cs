// recipe: lifepod-treatment
// args: mode=s
// Only "use" triggers the native button. No vitals or remote state are staged.
((System.Func<string>)(() => {
	var body = PlayerCamera.main.body;
	var button = UnityEngine.Object.FindObjectsOfType<LifepodButton>().FirstOrDefault(b => b.type == 1 && b.controller && b.controller.shower);
	if (!body || !button) return "{\"ok\":false,\"error\":\"no-shower\"}";
	var shower = button.controller.shower;
	if ({{s:mode}} == "use") button.OnUse();
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, shower.activated, shower.enabled,
		body.dirtyness, body.snowAmount, treated = body.limbs.Count(l => l.disinfectionTime > 0f),
		disinfection = body.limbs.Min(l => l.disinfectionTime), x = button.transform.position.x, y = button.transform.position.y });
}))()
