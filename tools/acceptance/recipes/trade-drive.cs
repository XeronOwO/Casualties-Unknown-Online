// recipe: trade-drive
// args: mode=s index=n type=s
// serves: item-creation-registration-first row 7 (the trade regression: a purchase's item creation is registered)
//         and the trader give's judged-item requirement (a give names an INSTANCE the host already judged)
// returns: ok, mode, index, type, traderCount, traderX, traderY, valueGiven, totalValueGiven, reputation, itemCount, buildHealth, traders, credited, valueBefore, valueAfter, totalBefore, totalAfter, priceExpected, stockBefore, stockAfter, stockRemoved, bought, boughtType, beforeCount, afterCount, products, productsShown, invalidRows, reason, error, detail, instanceId, distance
//
// Drives the game's own trader entry on the NEAREST TraderScript:
//   mode=panel  — compare the displayed merchant, reputation, bar, lifetime credit, current balance and product rows with the open trader.
//   mode=list   — the traders in this scene with their credit (valueGiven), reputation, stock and
//     build health (the purchase gate).
//   mode=create — Utils.Create(<type>) at the body's position and NOTHING else: the item lies where the
//     body stands, the game's own Item.Start runs on a later frame, its instance id is allocated and its
//     creation report is judged by the host. A give of an item created in the SAME eval names instance 0
//     (the object is destroyed before its Start ever runs) and the host refuses it by name, so the
//     fixture is TWO steps: create here, give next.
//   mode=give   — the nearest live world item of <type> WITHIN 8 units of the body that carries an
//     instance id, handed to the trader through TraderScript.GiveItem: the native credit path, on an item
//     the host has already judged. A refused give (no value, lifetime cap, contents) is reported through
//     credited=false, never as a silent ok; no judged item in reach is `no-judged-item`, which tells the
//     caller to run mode=create and let a frame pass.
//   mode=buy    — TraderScript.TryPurchase on the trader's stock entry <index>: the native purchase
//     creates the item on this side (Utils.Create + AutoPickUpItem) — the LOCAL creation half; the
//     run reads the host's table with container-read mode=host. The two distinct refusal gates
//     (build.health < 200, valueGiven < price) are pre-read and reported through reason, so a
//     refusal is never confused with a purchase. mode=carried reads identified copies of <type> across
//     the native body's slots, containers and wearables. The driver substitutes every declared argument.
// The id reader is a delegate over the const flags only: the evaluator's Mono REPL refuses a
// delegate that captures a local. One eval.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var mode = {{s:mode}};
	var index = (int)({{n:index}});
	var type = {{s:type}};
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	var idOf = new System.Func<Item, ulong>(delegate(Item probe) {
		var components = probe.GetComponents<UnityEngine.Component>();
		for (var c = 0; c < components.Length; c++) {
			if (components[c] == null || components[c].GetType().Name != "ItemInstanceId") { continue; }
			var idField = components[c].GetType().GetField("Id", flags);
			if (idField != null) { return System.Convert.ToUInt64(idField.GetValue(components[c])); }
			var idProperty = components[c].GetType().GetProperty("Id", flags);
			if (idProperty != null) { return System.Convert.ToUInt64(idProperty.GetValue(components[c], null)); }
			return 0UL;
		}
		return 0UL;
	});
	if (mode == "carried") {
		var held = body.GetAllItemsThorough();
		var ids = new System.Text.StringBuilder();
		for (var i = 0; i < held.Count; i++) {
			var item = held[i];
			if (item == null || item.id != type || idOf(item) == 0UL) { continue; }
			if (ids.Length != 0) { ids.Append(','); }
			ids.Append('"').Append(idOf(item).ToString(inv)).Append('"');
		}
		return "{\"ok\":true,\"ids\":[" + ids + "]}";
	}
	var found = UnityEngine.Object.FindObjectsOfType(typeof(TraderScript));
	if (found == null || found.Length == 0) { return "{\"ok\":false,\"error\":\"no-trader\",\"detail\":\"no TraderScript is in this scene\"}"; }
	TraderScript trader = null;
	var best = 0f;
	for (var i = 0; i < found.Length; i++) {
		var candidate = found[i] as TraderScript;
		if (candidate == null) { continue; }
		var distance = UnityEngine.Vector2.Distance(candidate.transform.position, body.transform.position);
		if (trader == null || distance < best) { trader = candidate; best = distance; }
	}
	var camera = PlayerCamera.main;
	if (camera.tradeMenu != null && camera.tradeMenu.activeSelf && camera.currentTrader != null) {
		trader = camera.currentTrader;
	}
	var stock = trader.items != null ? trader.items.Count : 0;
	var buildHealth = -1;
	var buildField = typeof(TraderScript).GetField("build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
	if (buildField != null) {
		var buildValue = buildField.GetValue(trader);
		if (buildValue != null) {
			var healthField = buildValue.GetType().GetField("health", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
			if (healthField != null) { buildHealth = System.Convert.ToInt32(healthField.GetValue(buildValue), inv); }
		}
	}
	var positionX = trader.transform.position.x.ToString("0.###", inv);
	var positionY = trader.transform.position.y.ToString("0.###", inv);
	if (mode == "panel") {
		if (!camera.tradeMenu.activeSelf || camera.currentTrader != trader) { return "{\"ok\":false,\"error\":\"no-open-trader\"}"; }
		var rep = UnityEngine.Mathf.Clamp((int)trader.reputation, 0, 200);
		var credit = "<sprite index=9>" + trader.valueGiven + " <color=#333333><size=70%>(" + trader.totalValueGiven + "/" + TraderScript.MAX_VALUE_GIVEN + ")";
		var productsShown = 0;
		var invalidRows = 0;
		var expected = new System.Collections.Generic.List<TraderItem>();
		foreach (var offer in trader.items)
		{
			if (!trader.collapsedCategories.Contains(offer.preference)) { expected.Add(offer); }
		}
		foreach (UnityEngine.Transform row in camera.traderInventory)
		{
			if (row.childCount < 8) { continue; }
			if (productsShown >= expected.Count) { invalidRows++; continue; }
			var offer = expected[productsShown++];
			var info = Item.GetItem(offer.id);
			var cost = trader.ItemPrice(offer);
			var price = cost == 0 ? Locale.GetOther("free") : Locale.GetOther("costs") + cost;
			var weight = string.Format("{0}{1:0.##}u", Locale.GetOther("weighs"), info.weight);
			if (row.GetChild(1).GetComponent<UnityEngine.UI.Image>().sprite == null
				|| row.GetChild(2).GetComponent<TMPro.TextMeshProUGUI>().text != info.fullName
				|| row.GetChild(4).GetComponent<TMPro.TextMeshProUGUI>().text != price
				|| row.GetChild(5).GetComponent<TMPro.TextMeshProUGUI>().text != weight)
			{
				invalidRows++;
			}
		}
		var matches = productsShown == expected.Count && invalidRows == 0
			&& camera.traderRepText.text == "<sprite index=18>" + rep
			&& camera.traderValueText.text == credit
			&& camera.traderNameText.text == Locale.GetOther(camera.TraderIndexToLocaleName())
			&& UnityEngine.Mathf.Abs(camera.traderRepBar.fillAmount - UnityEngine.Mathf.Clamp01(trader.reputation / 200f)) < 0.001f;
		return Newtonsoft.Json.JsonConvert.SerializeObject(new { ok = matches, trader.character, trader.valueGiven, trader.totalValueGiven,
			trader.reputation, bar = camera.traderRepBar.fillAmount, name = camera.traderNameText.text,
			creditText = camera.traderValueText.text, repText = camera.traderRepText.text, stock, productsShown, invalidRows });
	}
	if (mode == "list") {
		var sb = new System.Text.StringBuilder();
		var traders = 0;
		for (var i = 0; i < found.Length && i < 8; i++) {
			var candidate = found[i] as TraderScript;
			if (candidate == null) { continue; }
			if (traders > 0) { sb.Append(','); }
			traders = traders + 1;
			sb.Append("{\"character\":").Append(candidate.character.ToString(inv));
			sb.Append(",\"x\":").Append(candidate.transform.position.x.ToString("0.###", inv));
			sb.Append(",\"y\":").Append(candidate.transform.position.y.ToString("0.###", inv));
			sb.Append(",\"valueGiven\":").Append(candidate.valueGiven.ToString(inv));
			sb.Append(",\"totalValueGiven\":").Append(candidate.totalValueGiven.ToString(inv));
			sb.Append(",\"reputation\":").Append(candidate.reputation.ToString("0.###", inv));
			sb.Append(",\"hostility\":").Append(candidate.hostility.ToString("0.###", inv));
			sb.Append(",\"stock\":").Append((candidate.items != null ? candidate.items.Count : 0).ToString(inv));
			var candidateHealth = -1;
			var candidateBuildField = typeof(TraderScript).GetField("build", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
			if (candidateBuildField != null) {
				var candidateBuild = candidateBuildField.GetValue(candidate);
				if (candidateBuild != null) {
					var candidateHealthField = candidateBuild.GetType().GetField("health", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
					if (candidateHealthField != null) { candidateHealth = System.Convert.ToInt32(candidateHealthField.GetValue(candidateBuild), inv); }
				}
			}
			sb.Append(",\"buildHealth\":").Append(candidateHealth.ToString(inv));
			sb.Append(",\"items\":[");
			var items = candidate.items;
			if (items != null) {
				for (var s = 0; s < items.Count && s < 12; s++) {
					if (s > 0) { sb.Append(','); }
					sb.Append("{\"id\":\"").Append(items[s].id).Append('"');
					sb.Append(",\"value\":").Append(items[s].value.ToString(inv));
					sb.Append(",\"price\":").Append(candidate.ItemPrice(items[s]).ToString(inv));
					sb.Append(",\"preference\":").Append(((int)items[s].preference).ToString(inv));
					sb.Append(",\"bought\":").Append(items[s].bought ? "true" : "false");
					sb.Append('}');
				}
			}
			sb.Append("]}");
		}
		var cheapestIndex = -1;
		var cheapestPrice = -1;
		if (trader.items != null) {
			for (var p = 0; p < trader.items.Count; p++) {
				var priced = trader.ItemPrice(trader.items[p]);
				if (priced <= 0) { continue; }
				if (cheapestIndex < 0 || priced < cheapestPrice) { cheapestIndex = p; cheapestPrice = priced; }
			}
		}
		var menuOpen = (PlayerCamera.main != null && PlayerCamera.main.tradeMenu != null && PlayerCamera.main.tradeMenu.activeSelf) ? "true" : "false";
		return "{\"ok\":true,\"mode\":\"list\",\"traderCount\":" + traders.ToString(inv)
			+ ",\"cheapestIndex\":" + cheapestIndex.ToString(inv) + ",\"cheapestPrice\":" + cheapestPrice.ToString(inv)
			+ ",\"menuOpen\":" + menuOpen
			+ ",\"traderX\":" + positionX + ",\"traderY\":" + positionY
			+ ",\"buildHealth\":" + buildHealth.ToString(inv)
			+ ",\"valueGiven\":" + trader.valueGiven.ToString(inv)
			+ ",\"totalValueGiven\":" + trader.totalValueGiven.ToString(inv)
			+ ",\"reputation\":" + trader.reputation.ToString("0.###", inv)
			+ ",\"itemCount\":" + stock.ToString(inv)
			+ ",\"traders\":[" + sb.ToString() + "]}";
	}
	if (mode == "create") {
		var created = Utils.Create(type, body.transform.position, 0f);
		if (created == null) { return "{\"ok\":false,\"error\":\"create-failed\",\"detail\":\"Utils.Create returned nothing for " + type + "\"}"; }
		var createdItem = created.GetComponent<Item>();
		if (createdItem == null) {
			UnityEngine.Object.Destroy(created);
			return "{\"ok\":false,\"error\":\"create-failed\",\"detail\":\"the created object is not an Item\"}";
		}
		return "{\"ok\":true,\"mode\":\"create\",\"type\":\"" + type + "\""
			+ ",\"instanceId\":" + idOf(createdItem).ToString(inv)
			+ ",\"x\":" + createdItem.transform.position.x.ToString("0.###", inv)
			+ ",\"y\":" + createdItem.transform.position.y.ToString("0.###", inv)
			+ ",\"itemCount\":" + stock.ToString(inv) + "}";
	}
	if (mode == "give") {
		// The host judges the give against its own row for the INSTANCE the report names, so the item must
		// already have an id and a judged creation: one created inside this eval would be destroyed before
		// its Start runs and would report instance 0. Search the world item set for an id-carrying item of
		// the requested type in reach of the body — that is the fixture mode=create left behind.
		var worldItems = UnityEngine.Object.FindObjectsOfType(typeof(Item));
		Item given = null;
		var givenDistance = 0f;
		for (var i = 0; i < worldItems.Length; i++) {
			var candidate = worldItems[i] as Item;
			if (candidate == null || candidate.id != type) { continue; }
			if (idOf(candidate) == 0UL) { continue; }
			// The game refuses a container that still holds something (TraderScript.GiveItem reads
			// Container.GetHoldingWeight). Skip those here: the member's own bag keeps its contents between
			// rows, and the bag mode=create left on the ground is empty (measured 2026-11-25).
			var contents = candidate.GetComponent<Container>();
			if (contents != null && contents.GetHoldingWeight() > 0f) { continue; }
			var candidateDistance = UnityEngine.Vector2.Distance(candidate.transform.position, body.transform.position);
			if (candidateDistance > 8f) { continue; }
			if (given == null || candidateDistance < givenDistance) { given = candidate; givenDistance = candidateDistance; }
		}
		if (given == null) {
			return "{\"ok\":false,\"error\":\"no-judged-item\",\"detail\":\"no " + type + " within 8 units of the body carries an instance id — run mode=create first and let a frame pass, then give that same item\"}";
		}
		var givenId = idOf(given);
		var valueBefore = trader.valueGiven;
		var totalBefore = trader.totalValueGiven;
		var giveDetail = "";
		try { trader.GiveItem(given); }
		catch (System.Exception e) { giveDetail = (e.GetType().Name + ": " + e.Message).Replace("\\", "/").Replace("\"", "'"); }
		if (giveDetail.Length != 0) { return "{\"ok\":false,\"error\":\"give-failed\",\"detail\":\"" + giveDetail + "\"}"; }
		var valueAfter = trader.valueGiven;
		var totalAfter = trader.totalValueGiven;
		var credited = valueAfter > valueBefore || totalAfter > totalBefore;
		return "{\"ok\":true,\"mode\":\"give\",\"type\":\"" + type + "\""
			+ ",\"instanceId\":" + givenId.ToString(inv)
			+ ",\"distance\":" + givenDistance.ToString("0.###", inv)
			+ ",\"traderX\":" + positionX + ",\"traderY\":" + positionY
			+ ",\"valueBefore\":" + valueBefore.ToString(inv)
			+ ",\"valueAfter\":" + valueAfter.ToString(inv)
			+ ",\"totalBefore\":" + totalBefore.ToString(inv)
			+ ",\"totalAfter\":" + totalAfter.ToString(inv)
			+ ",\"credited\":" + (credited ? "true" : "false")
			+ ",\"reason\":\"" + (credited ? "" : "the trader took no credit (value 0, lifetime cap reached, or the item still holds contents)") + "\""
			+ ",\"itemCount\":" + stock.ToString(inv) + "}";
	}
	if (mode != "buy") { return "{\"ok\":false,\"error\":\"bad-mode\",\"detail\":\"mode must be list, create, give or buy\"}"; }
	if (index < 0 || index >= stock) {
		return "{\"ok\":false,\"error\":\"bad-index\",\"detail\":\"index must name a stock entry (0.." + (stock - 1).ToString(inv) + ")\"}";
	}
	var entry = trader.items[index];
	var reputationBefore = trader.reputation;
	var priceExpected = trader.ItemPrice(entry);
	var valueBeforeBuy = trader.valueGiven;
	var stockBefore = stock;
	var before = body.GetAllItemsThorough();
	var beforeCount = before.Count;
	var beforeIds = new System.Text.StringBuilder();
	for (var i = 0; i < before.Count; i++) {
		var item = before[i];
		if (item == null || item.id != entry.id || idOf(item) == 0UL) { continue; }
		if (beforeIds.Length != 0) { beforeIds.Append(','); }
		beforeIds.Append('"').Append(idOf(item).ToString(inv)).Append('"');
	}
	var buyDetail = "";
	try { trader.TryPurchase(entry); }
	catch (System.Exception e) { buyDetail = (e.GetType().Name + ": " + e.Message).Replace("\\", "/").Replace("\"", "'"); }
	if (buyDetail.Length != 0) { return "{\"ok\":false,\"error\":\"buy-failed\",\"detail\":\"" + buyDetail + "\"}"; }
	var after = body.GetAllItemsThorough();
	var stockAfter = trader.items != null ? trader.items.Count : 0;
	var stockRemoved = stockAfter < stockBefore;
	var sbProducts = new System.Text.StringBuilder();
	var products = 0;
	for (var i = 0; i < after.Count; i++) {
		var carried = after[i];
		if (carried == null || before.Contains(carried)) { continue; }
		if (products > 0) { sbProducts.Append(','); }
		products = products + 1;
		sbProducts.Append("{\"id\":\"").Append(idOf(carried).ToString(inv)).Append('"');
		sbProducts.Append(",\"type\":\"").Append(carried.id).Append("\"}");
	}
	var bought = products > 0 || stockRemoved;
	var buyReason = bought
		? ""
		: (valueBeforeBuy < priceExpected
			? "insufficient-credit: the trader's credit is below the price (give items first)"
			: (buildHealth >= 0 && buildHealth < 200 ? "trader-unusable: build.health is below 200" : "refused without a stock change"));
	return "{\"ok\":true,\"mode\":\"buy\",\"index\":" + index.ToString(inv)
		+ ",\"type\":\"" + entry.id + "\""
		+ ",\"traderX\":" + positionX + ",\"traderY\":" + positionY
		+ ",\"valueGiven\":" + trader.valueGiven.ToString(inv)
		+ ",\"totalValueGiven\":" + trader.totalValueGiven.ToString(inv)
		+ ",\"reputation\":" + trader.reputation.ToString("0.###", inv)
		+ ",\"buildHealth\":" + buildHealth.ToString(inv)
		+ ",\"itemCount\":" + stockAfter.ToString(inv)
		+ ",\"boughtType\":\"" + entry.id + "\""
		+ ",\"priceExpected\":" + priceExpected.ToString(inv)
		+ ",\"reputationBefore\":" + reputationBefore.ToString("0.###", inv)
		+ ",\"valueBefore\":" + valueBeforeBuy.ToString(inv)
		+ ",\"stockBefore\":" + stockBefore.ToString(inv)
		+ ",\"stockAfter\":" + stockAfter.ToString(inv)
		+ ",\"stockRemoved\":" + (stockRemoved ? "true" : "false")
		+ ",\"beforeCount\":" + beforeCount.ToString(inv)
		+ ",\"beforeIds\":[" + beforeIds + "]"
		+ ",\"afterCount\":" + after.Count.ToString(inv)
		+ ",\"bought\":" + (bought ? "true" : "false")
		+ ",\"reason\":\"" + buyReason + "\""
		+ ",\"products\":[" + sbProducts.ToString() + "]}";
}))()
