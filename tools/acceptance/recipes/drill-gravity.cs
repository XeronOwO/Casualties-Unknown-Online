// recipe: drill-gravity
// args: route=s
// serves: world-commands
// Compare the actual native delegate with CUO's command in the owned host.
// A short-lived pool limits the sample to the two drills in the tool table.
((System.Func<string>)(() => {
	var route = {{s:route}};
	var body = PlayerCamera.main.body;
	const string sample = "acceptancedrills";
	var pool = ItemLootPool.pool;
	var tools = pool["tool"].FindAll(name => name == "heavydrill" || name == "minilaserdrill");
	if (tools.Count != 2 || pool.ContainsKey(sample)) return "{\"ok\":false,\"error\":\"drill-pool\"}";
	var before = new System.Collections.Generic.HashSet<Item>(UnityEngine.Object.FindObjectsOfType<Item>());
	pool.Add(sample,tools);
	try
	{
		if (route == "native")
		{
			var native = ConsoleScript.SearchExact("spawncategory");
			if (native == null || native.custom) return "{\"ok\":false,\"error\":\"no-native-command\"}";
			native.action(new string[]{"spawncategory",sample,"player"});
		}
		else
		{
			var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
			var console = (CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl));
			if (!console.TryExecute("/spawncategory " + sample + " player")) return "{\"ok\":false,\"error\":\"command-rejected\"}";
		}
	}
	finally { pool.Remove(sample); }

	var rows = new System.Collections.Generic.List<object>();
	var aim = body.targetLookPos;
	var hand = body.handSlot;
	if (body.HoldingItem(hand)) body.DropItem(hand);
	try
	{
		foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
		{
			if (before.Contains(item) || !tools.Contains(item.id)) continue;
			var rb = item.GetComponent<UnityEngine.Rigidbody2D>();
			var initial = rb.gravityScale;
			// The native command ignores its position argument. Put only the
			// new sample in reach and leave its rigidbody settings untouched.
			item.transform.position = body.transform.position + UnityEngine.Vector3.up;
			UnityEngine.Physics2D.SyncTransforms();
			body.PickUpItem(item,hand);
			var held = body.GetItem(hand) == item && !rb.simulated;
			var inHand = rb.gravityScale;
			var thrown = item.id == "heavydrill";
			if (held && thrown)
			{
				body.targetLookPos = body.transform.position + new UnityEngine.Vector3(3f,3f,0f);
				body.ThrowItem(0.5f);
			}
			else if (held) body.DropItem(item);
			rows.Add(new {name=item.id,initial,held,inHand,thrown,released=rb.simulated && !item.transform.parent,after=rb.gravityScale,speed=rb.velocity.magnitude});
		}
	}
	finally { body.targetLookPos = aim; }
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,rows});
}))()
