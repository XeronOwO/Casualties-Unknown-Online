// recipe: fingerprint-block
// args: x=n y=n damage=n
// returns: ok, cellX, cellY, block, damage, error
//
// Takes the same world coordinates as the camera and swing probes. A positive
// damage value uses the native block damage entry. Zero reads the current cell.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	var worldX = (int){{n:x}};
	var worldY = (int){{n:y}};
	var damage = (float){{n:damage}};
	var cell = world.WorldToBlockPos(new Vector2(worldX + 0.5f, worldY + 0.5f));
	if (cell.x < 0 || cell.y < 0 || cell.x >= world.width || cell.y >= world.height) {
		return "{\"ok\":false,\"error\":\"outside-world\"}";
	}
	if (damage > 0f && world.GetBlock(cell) != 0) {
		world.DamageBlock(cell, damage, true, false, false);
	}
	var row = world.GetBlockDamage(cell);
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	return "{\"ok\":true"
		+ ",\"cellX\":" + cell.x.ToString(inv) + ",\"cellY\":" + cell.y.ToString(inv)
		+ ",\"block\":" + world.GetBlock(cell).ToString(inv)
		+ ",\"damage\":" + (row != null ? row.damage : -1f).ToString("0.###", inv) + "}";
}))()
