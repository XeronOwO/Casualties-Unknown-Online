// recipe: body-lane
// args: jump=n
// returns: ok, x, y, jump, error
// Remember the native starting platform before moving the participants in this run.
// A second direction starts from the same clear position. Never change terrain.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var body = PlayerCamera.main ? PlayerCamera.main.body : null;
	if (!world || !body || !world.worldExists || world.generatingWorld)
	{
		return "{\"ok\":false,\"error\":\"world-not-ready\"}";
	}
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.body-lane";
	var first = domain.GetData(key) as System.Tuple<Body, int, Vector3>;
	var reset = first != null && first.Item1 == body && first.Item2 == world.biomeDepth;
	if (!reset)
	{
		var start = body.transform.position;
		first = System.Tuple.Create(body, (int)world.biomeDepth, start);
		domain.SetData(key, first);
	}

	var jump = {{n:jump}} != 0;
	var position = first.Item3;
	if (jump && world.biomeDepth == 0 && world.biomeOverride == WorldGeneration.OverrideSceneType.None)
	{
		// Body.PlaceBody and WorldPlacePlayer centre the starting pod at x = 0.
		// Both owners use its opening, keeping their own observed floor height.
		position.x = 0f;
	}
	if (reset || jump)
	{
		body.transform.position = position;
		body.rb.position = position;
		body.rb.velocity = Vector2.zero;
		body.lastTimeStepVelocity = Vector2.zero;
		Physics2D.SyncTransforms();
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = position.x, y = position.y, jump });
}))()
