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
	if (jump)
	{
		// The sides of the starting pod have a low lintel. A standing body fits
		// under it, but a jump there immediately strikes the ceiling.
		var mask = LayerMask.GetMask("Ground");
		var box = body.col;
		var size = (Vector2)box.bounds.size;
		var offset = (Vector2)(box.bounds.center - body.transform.position);
		var height = size.y * 0.5f;
		const float rise = 6f;
		var found = false;
		for (var i = 0; i <= 32; i++)
		{
			var side = i % 2 == 0 ? 1f : -1f;
			var x = first.Item3.x + side * ((i + 1) / 2) * 0.5f;
			var hit = Physics2D.Raycast(new Vector2(x, first.Item3.y + 0.5f), Vector2.down, height + 2f, mask);
			if (hit.collider == null || hit.normal.y < 0.9f)
			{
				continue;
			}
			var center = new Vector2(x, hit.point.y + height + 0.08f);
			var column = new Vector2(size.x + 0.2f, size.y + rise);
			if (Physics2D.OverlapBox(center + Vector2.up * (rise * 0.5f), column, 0f, mask))
			{
				continue;
			}
			position = new Vector3(center.x - offset.x, center.y - offset.y, position.z);
			found = true;
			break;
		}
		if (!found)
		{
			return "{\"ok\":false,\"error\":\"no-clear-jump-column\"}";
		}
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
