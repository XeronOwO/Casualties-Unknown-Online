// recipe: story-screen
// args: mode=s
// serves: ending, lab-all-chipped, lab-all-unchipped
// returns: ok, covered, page, count, list, showsPeer, markers, hovered, withinScreen
// Observe the rendered page, its last-click prompt and hover contents. Never export player names or story text.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (!camera || !camera.mainCanvas) return "{\"ok\":false,\"error\":\"no-canvas\"}";
	var mode = {{s:mode}};
	var canvas = camera.mainCanvas;
	var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
	var labels = UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>().Where(t => t.isActiveAndEnabled && t.color.a > 0f).ToArray();
	var count = labels.FirstOrDefault(t => t.name == "Story Progress Text");
	var list = labels.FirstOrDefault(t => t.name == "Story Readers Text");
	var page = canvas.GetComponentsInChildren<ScrollableText>().FirstOrDefault(t => !t.enabled && t.text && t.text.isActiveAndEnabled);
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.story.transition";
	if (mode == "watch" && page) {
		var world = WorldGeneration.world;
		var cover = page.transform.GetChild(0).gameObject;
		var markers = Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Where(t => t.name == "Marker Label").ToArray();
		var sample = new int[4];
		domain.SetData(key, sample);
		System.Collections.IEnumerator Watch() {
			var start = Time.realtimeSinceStartup;
			var rendered = new WaitForEndOfFrame();
			while (world && Time.realtimeSinceStartup - start < 95f) {
				yield return rendered;
				if (!world) yield break;
				if (world.generatingWorld || world.loadingObject.activeInHierarchy) {
					sample[3] = 1;
					yield break;
				}
				sample[0]++;
				if (!cover || !cover.activeInHierarchy) sample[1]++;
				if (markers.Any(t => t && t.isActiveAndEnabled)) sample[2]++;
			}
		}
		camera.StartCoroutine(Watch());
	}
	var transition = domain.GetData(key) as int[] ?? new int[4];
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var peer = session.Members.FirstOrDefault(m => m.Handshaken && m.InWorld && m.SteamId != session.LocalSteamId);
	var point = count ? RectTransformUtility.WorldToScreenPoint(uiCamera, count.rectTransform.TransformPoint(count.rectTransform.rect.center)) : Vector2.zero;
	if (mode == "hover" || mode == "leave") {
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
		var input = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput, CasualtiesUnknownOnline.Acceptance", true);
		input.GetMethod("Install", flags).Invoke(null, new object[] { false });
		input.GetMethod("MoveTo", flags).Invoke(null, mode == "hover" ? new object[] { point.x, point.y } : new object[] { 1f, 1f });
	}
	bool Fits(TMPro.TextMeshProUGUI label) {
		if (!label) return true;
		var corners = new Vector3[4];
		label.rectTransform.GetWorldCorners(corners);
		return label.textInfo.characterCount > 0 && !label.isTextOverflowing && System.Linq.Enumerable.All(corners, c => {
			var p = RectTransformUtility.WorldToScreenPoint(uiCamera, c);
			return p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;
		});
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, covered = page && page.transform.GetChild(0).gameObject.activeInHierarchy,
		page = page && page.text.textInfo.characterCount > 0 && page.text.text == HarmonyLib.Traverse.Create(page).Field("desiredText").GetValue<string>(),
		count = count && count.text.Contains("(1/2)"), list = list != null, showsPeer = list && peer != null && peer.DisplayName.Length > 0 && list.text.Contains(peer.DisplayName),
		markers = labels.Count(t => t.name == "Marker Label"), hovered = count && RectTransformUtility.RectangleContainsScreenPoint(count.rectTransform, Input.mousePosition, uiCamera),
		withinScreen = Fits(count) && Fits(list), x = point.x, y = point.y,
		frames = transition[0], gaps = transition[1], leaks = transition[2], loading = transition[3] != 0
	});
}))()
