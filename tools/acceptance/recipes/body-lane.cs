// recipe: body-lane
// args: none
// returns: ok, x, y, error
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
	if (first == null || first.Item1 != body || first.Item2 != world.biomeDepth)
	{
		var start = body.transform.position;
		first = System.Tuple.Create(body, (int)world.biomeDepth, start);
		domain.SetData(key, first);
	}
	else
	{
		body.transform.position = first.Item3;
		body.rb.velocity = Vector2.zero;
		body.lastTimeStepVelocity = Vector2.zero;
		Physics2D.SyncTransforms();
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = first.Item3.x, y = first.Item3.y });
}))()
