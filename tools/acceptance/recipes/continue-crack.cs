// recipe: continue-crack
// args: none
// returns: ok, x, y, block, damage, error
// Simulate a generated tile missing from the next generation. Only the native
// damage list carries the material into the archive, with no SetBlock diff.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var grid = (ushort[,])world.GetType().GetField("worldBlocks", flags).GetValue(world);
	var body = world.WorldToBlockPos(PlayerCamera.main.body.transform.position);
	for (var y = grid.GetLength(1) - 24; y >= 24; y--) {
		for (var x = 24; x < grid.GetLength(0) - 24; x++) {
			var cell = new Vector2Int(x, y);
			if ((cell - body).sqrMagnitude < 4096 || grid[x,y] != 0 || grid[x+1,y] != 0 || grid[x+2,y] != 0) { continue; }
			if (world.GetBlockDamage(cell) != null || world.GetBlockDamage(new Vector2Int(x+1,y)) != null) { continue; }
			world.SetBlockNoUpdate(cell, 1);
			world.DamageBlock(cell, 30f, false, false, true);
			var row = world.GetBlockDamage(cell);
			if (row == null || row.damage != 30f) { return "{\"ok\":false,\"error\":\"no-crack\"}"; }
			return "{\"ok\":true,\"x\":" + x + ",\"y\":" + y + ",\"block\":1,\"damage\":30}";
		}
	}
	return "{\"ok\":false,\"error\":\"no-air-pair\"}";
}))()
