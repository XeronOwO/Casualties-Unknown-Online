// recipe: body-ownership
// args: none
// returns: ok, depth, cover, noclip, unchipped, bodies (including airEmitters and waterEmitters)
// Read the rendered rigs, not only the network records that were sent to them.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null || !WorldGeneration.world) { return "{\"ok\":false}"; }
	var local = camera.body;
	// A mounted rider is parented to the carrier. Identify the driver on the body itself.
	var remote = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
		.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
	var rows = new System.Collections.Generic.List<string>();
	var number = new System.Func<float, string>(value => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
	var yes = new System.Func<bool, string>(value => value ? "true" : "false");
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var mat = typeof(Limb).GetField("mat", flags);
	var air = typeof(Limb).GetField("bleedPart", flags);
	var water = typeof(Limb).GetField("waterBleedPart", flags);
	foreach (var body in UnityEngine.Object.FindObjectsOfType<Body>()) {
		var root = body.transform.root;
		if (body != local && !body.GetComponent(remote)) { continue; }
		var own = body.bodyAnimator && body.armsAnimator && body.bodyAnimator.transform.root == root && body.armsAnimator.transform.root == root;
		var blood = 0f;
		var bleed = 0f;
		var overlay = 0f;
		var particles = 0;
		var rate = 0f;
		var airEmitters = 0;
		var waterEmitters = 0;
		foreach (var limb in body.limbs) {
			if (limb == null) { continue; }
			own = own && limb.body == body && limb.transform.root == root && (!limb.animLimb || limb.animLimb.root == root);
			blood += limb.furBloodAmount;
			bleed += limb.bleedAmount;
			var material = mat.GetValue(limb) as UnityEngine.Material;
			if (material && material.HasProperty("_BloodOverlay")) { overlay += material.GetFloat("_BloodOverlay"); }
			var airParticles = air.GetValue(limb) as UnityEngine.ParticleSystem;
			if (airParticles) {
				airEmitters++;
				particles += airParticles.particleCount;
				rate += airParticles.emission.rateOverTime.constant;
			}
			var waterParticles = water.GetValue(limb) as UnityEngine.ParticleSystem;
			if (waterParticles) {
				waterEmitters++;
				particles += waterParticles.particleCount;
				rate += waterParticles.emission.rateOverTime.constant;
			}
		}
		rows.Add("{\"local\":" + yes(body == local) + ",\"ownRig\":" + yes(own)
			+ ",\"character\":" + body.charType + ",\"x\":" + number(body.transform.position.x)
			+ ",\"y\":" + number(body.transform.position.y) + ",\"crouch\":" + number(body.crouchAmount)
			+ ",\"right\":" + yes(body.isRight) + ",\"climbing\":" + yes(body.currentClimbable != null)
			+ ",\"alive\":" + yes(body.alive) + ",\"crouching\":" + yes(body.crouching)
			+ ",\"bodyAnim\":" + number(body.bodyAnimator.GetFloat("CrouchAmount")) + ",\"armAnim\":" + number(body.armsAnimator.GetFloat("CrouchAmount"))
			+ ",\"simulated\":" + yes(body.rb && body.rb.simulated) + ",\"brain\":" + number(body.brainHealth)
			+ ",\"push\":" + number(body.liquidRagdollBar) + ",\"stamina\":" + number(body.stamina)
			+ ",\"bleed\":" + number(bleed) + ",\"fur\":" + number(blood) + ",\"overlay\":" + number(overlay)
			+ ",\"particles\":" + particles + ",\"rate\":" + number(rate)
			+ ",\"airEmitters\":" + airEmitters + ",\"waterEmitters\":" + waterEmitters + "}");
	}
	return "{\"ok\":true,\"depth\":" + WorldGeneration.world.biomeDepth + ",\"cover\":" + yes(ScrollableText.textExists)
		+ ",\"noclip\":" + yes(ConsoleScript.instance && ConsoleScript.instance.noClip)
		+ ",\"unchipped\":" + yes(WorldGeneration.unchipped) + ",\"bodies\":[" + string.Join(",", rows.ToArray()) + "]}";
}))()
