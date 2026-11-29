// recipe: saved-character-file
// args: guest=s
// returns: ok, found, count, items (id/instanceId/label/swatch per stored item)
//
// Reads the requested peer's character from the host's latest live.cuoz.
// Read the owner recorded in the payload, since archive names vary by transport.
((System.Func<string>)(() => {
	ulong guest;
	if (!ulong.TryParse({{s:guest}}, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out guest)
		|| guest == 0) { return "{\"ok\":false,\"error\":\"invalid-peer\"}"; }
	var root = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
	if (string.IsNullOrEmpty(root)) { return "{\"ok\":false,\"error\":\"no-save-root\"}"; }
	string world = null;
	var newest = System.DateTime.MinValue;
	foreach (var dir in System.IO.Directory.GetDirectories(root)) {
		var liveFile = System.IO.Path.Combine(dir, "live.cuoz");
		if (!System.IO.File.Exists(liveFile)) { continue; }
		var stamp = System.IO.File.GetLastWriteTimeUtc(liveFile);
		if (stamp > newest) { newest = stamp; world = dir; }
	}
	if (world == null) { return "{\"ok\":true,\"found\":false}"; }
	var live = System.IO.Path.Combine(world, "live.cuoz");
	var records = new System.Text.StringBuilder();
	var count = 0;
	var found = false;
	using (var zip = System.IO.Compression.ZipFile.OpenRead(live)) {
		foreach (var entry in zip.Entries) {
			if (!entry.FullName.StartsWith("characters/", System.StringComparison.Ordinal) || !entry.FullName.EndsWith(".json", System.StringComparison.Ordinal)) { continue; }
			using (var reader = new System.IO.StreamReader(entry.Open())) {
				using (var doc = System.Text.Json.JsonDocument.Parse(reader.ReadToEnd())) {
					var top = doc.RootElement;
					System.Text.Json.JsonElement character;
					if (top.ValueKind == System.Text.Json.JsonValueKind.Array) {
						if (top.GetArrayLength() == 0) { continue; }
						character = top[0];
					} else {
						character = top;
					}
					if (character.ValueKind != System.Text.Json.JsonValueKind.Object
						|| !character.TryGetProperty("ownerSteamId", out var owner)
						|| owner.ValueKind != System.Text.Json.JsonValueKind.Number
						|| !owner.TryGetUInt64(out var ownerId) || ownerId != guest
						|| !character.TryGetProperty("items", out var items) || items.ValueKind != System.Text.Json.JsonValueKind.Array) { continue; }
					found = true;
					var stack = new System.Collections.Generic.Stack<System.Text.Json.JsonElement>();
					for (var i = items.GetArrayLength() - 1; i >= 0; i--) { stack.Push(items[i]); }
					while (stack.Count > 0) {
						var item = stack.Pop();
						if (count > 0) { records.Append(','); }
						var itemId = item.TryGetProperty("itemId", out var iid) && iid.ValueKind == System.Text.Json.JsonValueKind.String ? iid.GetString() : "";
						var label = item.TryGetProperty("label", out var lbl) && lbl.ValueKind == System.Text.Json.JsonValueKind.String ? lbl.GetString() : "";
						var swatch = item.TryGetProperty("colorSwatch", out var sw) && sw.ValueKind == System.Text.Json.JsonValueKind.Number ? sw.GetInt32() : 0;
						var identity = item.TryGetProperty("instanceId", out var iidValue) && iidValue.ValueKind == System.Text.Json.JsonValueKind.Number ? iidValue.GetUInt64() : 0UL;
						records.Append("{\"id\":\"").Append((itemId ?? "").Replace("\"", "'")).Append("\",\"label\":\"").Append((label ?? "").Replace("\"", "'")).Append("\",\"swatch\":").Append(swatch).Append(",\"instanceId\":\"").Append(identity).Append("\"}");
						count++;
						if (item.TryGetProperty("contents", out var contents) && contents.ValueKind == System.Text.Json.JsonValueKind.Array) {
							for (var c = contents.GetArrayLength() - 1; c >= 0; c--) { stack.Push(contents[c]); }
						}
					}
				}
			}
			if (found) { break; }
		}
	}
	return "{\"ok\":true,\"found\":" + (found ? "true" : "false") + ",\"count\":" + count + ",\"items\":[" + records + "]}";
}))()
