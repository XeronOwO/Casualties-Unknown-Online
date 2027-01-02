// recipe: techball-motion
// args: mode=s x=s y=s
// serves: techball-motion
// Keep the host by the surface entrance. Approach a separate capsule from the guest only.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var point = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
	var body = PlayerCamera.main.body;
	var world = WorldGeneration.world;
	if (mode == "place") {
		point = (Vector2)body.transform.position + new Vector2(85f, -34f);
		world.GenerateBlockCircle(point, 6, 0, 1f, 1f, true, false, false);
		Utils.Create("techball", point, 0f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = point.x, y = point.y });
	}
	if (mode == "approach") {
		var destination = point + new Vector2(-3f, 0f);
		body.transform.position = destination;
		body.rb.position = destination;
		body.rb.velocity = Vector2.zero;
	}
	var copies = UnityEngine.Object.FindObjectsOfType<TechballScript>(true);
	foreach (var ball in copies) {
		var marker = ball.GetComponent<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>();
		if (marker == null || marker.CellX != Mathf.FloorToInt(point.x) || marker.CellY != Mathf.FloorToInt(point.y)) continue;
		var rb = ball.GetComponent<Rigidbody2D>();
		if (mode == "hold") {
			typeof(TechballScript).GetField("timeBeforeJump", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(ball, 120f);
			rb.velocity = Vector2.zero;
			rb.angularVelocity = 0f;
			rb.gravityScale = 0f;
			rb.position = point + Vector2.up * 2f;
		}
		if (mode == "skew") rb.position = point + Vector2.down * 2f;
		var key = marker.Id + "/" + marker.CreationSequence;
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, key, copies = copies.Length, x = rb.position.x, y = rb.position.y,
			offset = Vector2.Distance(point, rb.position), distance = Vector2.Distance(body.transform.position, rb.position),
			frozen = rb.constraints == RigidbodyConstraints2D.FreezeAll,
			following = rb.bodyType == RigidbodyType2D.Kinematic
		});
	}
	return "{\"ok\":true,\"copies\":0,\"key\":\"\"}";
}))()
