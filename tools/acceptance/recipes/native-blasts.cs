// recipe: native-blasts
// args: mode=s
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main.body;
	if (mode == "bag") {
		body.hearingLoss = 0f;
		var obj = Utils.Create("gravbag", body.transform.position + Vector3.right * 5f, 0f);
		obj.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
		obj.GetComponent<BatteryItem>().batteryType = "largebattery";
		obj.GetComponent<Item>().condition = 1f;
	}
	var bag = Item.allItems.FirstOrDefault(i => i && i.id == "gravbag" && Vector2.Distance(i.transform.position, body.transform.position) < 30f);
	var tag = bag ? bag.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>() : null;
	if (mode == "near" && bag) {
		body.hearingLoss = 0f;
		body.transform.position = bag.transform.position + Vector3.left * 5f;
		body.rb.position = body.transform.position;
		body.rb.velocity = Vector2.zero;
	}
	if (mode == "normal" || mode == "keypad") {
		var pad = new KeypadMinigame(null, "1234");
		pad.current = mode == "normal" ? "229" : "2296";
		pad.CheckForMegalovania();
	}
	if (mode == "expire" && bag) {
		bag.GetComponent<BatteryItem>().batteryType = "largebattery";
		bag.condition = 0.004f;
		bag.GetComponent<CustomItemBehaviour>().Update();
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, id = tag ? tag.Id.ToString() : "0", hearing = body.hearingLoss, x = body.transform.position.x });
}))()
