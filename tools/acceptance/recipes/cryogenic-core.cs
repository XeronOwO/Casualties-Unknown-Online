// recipe: cryogenic-core
// args: mode=s
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main.body;
	if (mode == "make") {
		body.temperature = 37f;
		var obj = Utils.Create("cryogeniccore", body.transform.position + Vector3.right * 2f, 0f);
		obj.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
	}
	var core = Item.allItems.FirstOrDefault(i => i && i.id == "cryogeniccore"
		&& Vector2.Distance(i.transform.position, body.transform.position) < 24f);
	var tag = core ? core.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>() : null;
	if (mode == "near" && core) {
		body.temperature = 37f;
		body.transform.position = core.transform.position + Vector3.left * 2f;
		body.rb.position = body.transform.position;
	}
	if (mode == "hold" && core) {
		for (int i = 0; i < body.slots.Length; i++) {
			if (body.slots[i] != null && body.slots[i].canPickUp && !body.HoldingItem(i)) {
				body.PickUpItem(core, i, true);
				break;
			}
		}
	}
	if (mode == "heat") body.temperature = 42.5f;
	if (mode == "lava" && core) {
		var cell = WorldGeneration.world.WorldToBlockPos(core.transform.position);
		FluidManager.main.SetLiquid(cell.x, cell.y, 6);
		core.GetComponent<CustomItemBehaviour>().CryoActivate();
	}
	var distance = core ? Vector2.Distance(body.transform.position, core.transform.position) : -1f;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, held = core && core.transform.parent, id = tag ? tag.Id.ToString() : "0", temp = body.temperature, distance, frame = Time.frameCount });
}))()
