// recipe: connection-layout
// args: none
// serves: connection-layout
// returns: ok, ready, frame, width, height, steam, ip, steamStatus, lobbyError, lobby, address, ipJoin, notice, focused, lobbySaved, addressSaved, hasOldPing, lobbyField, clipped
((System.Func<string>)(() => {
	var panel = GameObject.Find("CUO Online UI Window");
	var content = panel != null ? panel.transform.Find("Scroll/Viewport/Content") : null;
	if (!content) return "{\"ok\":true,\"ready\":false}";
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var area = (RectTransform)content.parent;
	var labels = new System.Collections.Generic.Dictionary<string, float[]>();
	var clipped = new System.Collections.Generic.List<string>();
	var hasOldPing = false;
	var lobbyField = new float[0];
	foreach (var text in content.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
		if (string.IsNullOrWhiteSpace(text.text) || text.GetComponentInParent<TMPro.TMP_InputField>() != null) continue;
		if ((text.text == locale.T("home.ip_direct") || text.text == locale.T("home.steam_network"))
			&& text.GetComponentInParent<UnityEngine.UI.Button>() == null) continue;
		if (text.text.Contains("RTT")) hasOldPing = true;
		var rect = text.rectTransform;
		var centre = rect.TransformPoint(rect.rect.center);
		labels[text.text] = new[] { centre.x, centre.y, area.rect.Contains(area.InverseTransformPoint(centre)) ? 1f : 0f };
		if (text.isTextOverflowing) clipped.Add(text.gameObject.name);
	}
	System.Func<string, float[]> position = key => labels.TryGetValue(locale.T(key), out var point) ? point : new float[0];
	var focus = false;
	var lobbySaved = false;
	var addressSaved = false;
	foreach (var input in content.GetComponentsInChildren<TMPro.TMP_InputField>()) {
		focus |= input.isFocused;
		if (input.text == "test-room") {
			lobbySaved = true;
			var box = (RectTransform)input.transform;
			var p = box.TransformPoint(box.rect.center);
			lobbyField = new[] { p.x, p.y };
		}
		addressSaved |= input.text == "long-address-for-a-connection-layout-check.invalid";
	}
	var steam = position("home.steam_network");
	var ip = position("home.ip_direct");
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, ready = steam.Length > 0 && ip.Length > 0,
		frame = Time.frameCount, width = Screen.width, height = Screen.height,
		steam, ip, steamStatus = position("home.steam_status"), lobbyError = position("home.lobby_id_must_be_number"),
		lobby = position("home.join"), address = position("ip.address"), ipJoin = position("ip.join"), notice = position("ip.notice_confirm"),
		focused = focus, lobbySaved, addressSaved, hasOldPing, lobbyField, clipped
	});
}))()
