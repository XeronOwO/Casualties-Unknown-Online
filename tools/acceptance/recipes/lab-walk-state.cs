// recipe: lab-walk-state
// args: none
// serves: last-layer-gate timeout
// returns: native locomotion force, Rigidbody2D state and contact details
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (body == null || body.rb == null) {
		return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-body-rigidbody" });
	}

	var rigidbody = body.rb;
	var contacts = new UnityEngine.ContactPoint2D[12];
	var count = rigidbody.GetContacts(contacts);
	var names = new System.Collections.Generic.List<object>();
	for (var index = 0; index < count; index++) {
		var contact = contacts[index];
		names.Add(new {
			collider = contact.collider == null ? "" : contact.collider.name,
			other = contact.otherCollider == null ? "" : contact.otherCollider.name,
			normalX = contact.normal.x, normalY = contact.normal.y,
			x = contact.point.x, y = contact.point.y
		});
	}

	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, bodyId = body.GetInstanceID(), x = rigidbody.position.x, y = rigidbody.position.y,
		velocityX = rigidbody.velocity.x, velocityY = rigidbody.velocity.y, rigidbody.simulated,
		rigidbodyType = rigidbody.bodyType.ToString(), constraints = rigidbody.constraints.ToString(),
		sleeping = rigidbody.IsSleeping(), body.standing, body.grounded, body.forceNoMovement, body.forceWalk,
		movingAllowed = HarmonyLib.Traverse.Create(body).Field("movingAllowed").GetValue<bool>(),
		moveForce = body.actualMoveForce, maxSpeed = body.actualMaxSpeed, legSpeed = body.legSpeedMult,
		stamina = body.actualStaminaStrength, encumbrance = body.overEncumberance,
		body.temporarySlowdown, contacts = names
	});
}))()
