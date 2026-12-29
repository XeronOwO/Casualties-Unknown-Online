// recipe: craft-blood
// args: none
// serves: casualtiescraft-integration
// returns: ok, local, active, fill, blocksPointer, limbs, air, water, fraction, error
// Observe the selected patient without selecting a limb or triggering an injury.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var view = WoundView.view;
	if (camera == null || view == null || view.body == null || view.bloodFill == null)
		return "{\"ok\":false,\"error\":\"no-patient\"}";
	var body = view.body;
	var overlay = false;
	var blocks = false;
	var fill = 0f;
	foreach (UnityEngine.Transform child in view.bloodFill.transform.parent) {
		var image = child.GetComponent<UnityEngine.UI.Image>();
		if (image == null || image == view.bloodFill || image.sprite != view.bloodFill.sprite || !image.enabled
			|| image.color.b < 0.99f || image.color.r > 0.01f || !image.gameObject.activeInHierarchy) continue;
		overlay = true;
		blocks |= image.raycastTarget;
		fill = image.fillAmount;
	}
	var air = 0;
	var water = 0;
	var limbs = 0;
	var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	foreach (var limb in body.limbs) {
		if (limb == null) continue;
		limbs++;
		foreach (var field in new[]{"bleedPart","waterBleedPart"}) {
			var emitter = typeof(Limb).GetField(field,flags).GetValue(limb) as UnityEngine.ParticleSystem;
			if (emitter == null) continue;
			var color = emitter.main.startColor;
			if (color.colorMin.b > 0.95f && color.colorMax.b > 0.95f && color.colorMax.r < 0.4f) {
				if (field == "bleedPart") air++;
				else water++;
			}
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, local=body==camera.body, active=overlay,
		fill, blocksPointer=blocks, limbs, air, water, fraction=body.bloodVolumePercentage });
}))()
