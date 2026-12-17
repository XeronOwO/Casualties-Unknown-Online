// recipe: challenge-cover
// args: mode=s instance=n key=s
// serves: extra-challenges
// returns: ok, found, instance, key, order, cover, stock, overlaps, concealed, exposed
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var key = {{s:key}};
	var instance = (int){{n:instance}};
	if (mode == "stage") {
		var placed = Utils.Create("landmine", PlayerCamera.main.body.transform.position + new Vector3(9f, 5f, 0f), 0f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, instance = placed.GetInstanceID() });
	}
	var found = 0;
	SpriteRenderer mine = null;
	foreach (var stamp in UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>(true)) {
		if (stamp.Id != "landmine" || (instance != 0 && stamp.gameObject.GetInstanceID() != instance)) continue;
		var id = stamp.Id + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence;
		if (key.Length > 0 && id != key) continue;
		key = id;
		found++;
		mine = stamp.GetComponent<SpriteRenderer>();
	}
	if (found != 1 || mine == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, found });
	var bush = Resources.Load<GameObject>("drybush").GetComponent<SpriteRenderer>();
	var stock = Resources.Load<GameObject>("landmine").GetComponent<SpriteRenderer>().sortingOrder;
	// Isolate two sprites from terrain, fog and lighting without touching live renderers or the player's camera.
	var root = new GameObject("Acceptance cover");
	var target = RenderTexture.GetTemporary(128, 128, 24);
	var previous = RenderTexture.active;
	var pixels = new Texture2D(128, 128, TextureFormat.RGBA32, false);
	try {
		var camera = root.AddComponent<Camera>();
		camera.enabled = false;
		camera.orthographic = true;
		camera.orthographicSize = Mathf.Max(mine.sprite.bounds.size.x, mine.sprite.bounds.size.y);
		camera.clearFlags = CameraClearFlags.SolidColor;
		camera.backgroundColor = Color.clear;
		camera.cullingMask = 1 << 31;
		camera.targetTexture = target;
		System.Func<SpriteRenderer, SpriteRenderer> copy = original => {
			var obj = new GameObject(original.name);
			obj.layer = 31;
			obj.transform.SetParent(root.transform, false);
			var sprite = obj.AddComponent<SpriteRenderer>();
			sprite.sprite = original.sprite;
			sprite.sortingLayerID = original.sortingLayerID;
			sprite.sortingOrder = original.sortingOrder;
			obj.transform.localPosition = Vector3.forward * 10f - sprite.sprite.bounds.center;
			return sprite;
		};
		var trap = copy(mine);
		var cover = copy(bush);
		System.Func<bool, bool, Color32[]> frame = (showTrap, showCover) => {
			trap.enabled = showTrap;
			cover.enabled = showCover;
			camera.Render();
			RenderTexture.active = target;
			pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0, false);
			return pixels.GetPixels32();
		};
		var a = frame(true, false);
		var b = frame(false, true);
		var live = frame(true, true);
		trap.sortingOrder = stock;
		var retail = frame(true, true);
		int overlaps = 0, concealed = 0, exposed = 0;
		for (var i = 0; i < a.Length; i++) {
			if (a[i].a != 255 || b[i].a != 255 || a[i].Equals(b[i])) continue;
			overlaps++;
			if (live[i].Equals(b[i])) concealed++;
			if (retail[i].Equals(a[i])) exposed++;
		}
		camera.targetTexture = null;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found, key, order = mine.sortingOrder, cover = bush.sortingOrder, stock, overlaps, concealed, exposed });
	} finally {
		root.SetActive(false);
		UnityEngine.Object.Destroy(root);
		UnityEngine.Object.Destroy(pixels);
		RenderTexture.active = previous;
		RenderTexture.ReleaseTemporary(target);
	}
}))()
