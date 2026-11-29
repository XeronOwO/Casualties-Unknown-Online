// recipe: block-break-pair
// args: x=n y=n otherX=n otherY=n
// returns: ok, firstBefore, secondBefore, firstAfter, secondAfter
// Drives two native rock breaks in one game-thread invocation.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var first = new Vector2Int((int){{n:x}}, (int){{n:y}});
	var second = new Vector2Int((int){{n:otherX}}, (int){{n:otherY}});
	if (world == null || System.Math.Abs(first.x - second.x) + System.Math.Abs(first.y - second.y) != 1) {
		return "{\"ok\":false}";
	}
	var firstBefore = world.GetBlock(first);
	var secondBefore = world.GetBlock(second);
	if (firstBefore == 1 && secondBefore == 1) {
		world.DamageBlock(first, 5000f, true, false, false);
		world.DamageBlock(second, 5000f, true, false, false);
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = firstBefore == 1 && secondBefore == 1,
		firstBefore, secondBefore,
		firstAfter = world.GetBlock(first),
		secondAfter = world.GetBlock(second),
	});
}))()
