// recipe: challenge-cover
// args: key=s
// serves: extra-challenges
// returns: ok, found, key, order, cover, stock, overlaps, concealed, exposed
((System.Func<string>)(() => {
	var key = {{s:key}};
	// Continue regenerates the stock layer, not the session's runtime creation table.
	var found = 0;
	SpriteRenderer pad = null;
	foreach (var jump in UnityEngine.Object.FindObjectsOfType<JumpPadScript>()) {
		if (jump.GetComponent<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>() != null) continue;
		var pos = jump.transform.position;
		var id = "jumppad/" + Mathf.RoundToInt(pos.x * 10f) + "/" + Mathf.RoundToInt(pos.y * 10f);
		if (key.Length > 0 && id != key) continue;
		key = id;
		found++;
		pad = jump.GetComponent<SpriteRenderer>();
	}
	if (found != 1 || pad == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, found, key });
	var bush = Resources.Load<GameObject>("drybush").GetComponent<SpriteRenderer>();
	var stock = Resources.Load<GameObject>("jumppad").GetComponent<SpriteRenderer>().sortingOrder;
	// Isolate two sprites from terrain, fog and lighting without touching live renderers or the player's camera.
	var root = new GameObject("Acceptance cover");
	var target = RenderTexture.GetTemporary(128, 128, 24);
	var previous = RenderTexture.active;
	var pixels = new Texture2D(128, 128, TextureFormat.RGBA32, false);
	try {
		var camera = root.AddComponent<Camera>();
		camera.enabled = false;
		camera.allowHDR = false;
		camera.allowMSAA = false;
		camera.orthographic = true;
		camera.orthographicSize = Mathf.Max(pad.sprite.bounds.size.x, pad.sprite.bounds.size.y);
		camera.clearFlags = CameraClearFlags.SolidColor;
		camera.backgroundColor = Color.black;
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
		var trap = copy(pad);
		var cover = copy(bush);
		System.Func<bool, bool, Color32[]> frame = (showTrap, showCover) => {
			trap.enabled = showTrap;
			cover.enabled = showCover;
			camera.Render();
			RenderTexture.active = target;
			pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0, false);
			return pixels.GetPixels32();
		};
		// Some render paths write alpha=255 even for the clear colour. A fully opaque
		// pixel has to stay the same against both backgrounds, for each sprite independently.
		var darkPad = frame(true, false);
		var darkBush = frame(false, true);
		camera.backgroundColor = Color.white;
		var a = frame(true, false);
		var b = frame(false, true);
		var live = frame(true, true);
		trap.sortingOrder = stock;
		var retail = frame(true, true);
		System.Func<Color32, Color32, int> difference = (x, y) => System.Math.Max(System.Math.Abs(x.r - y.r),
			System.Math.Max(System.Math.Abs(x.g - y.g), System.Math.Abs(x.b - y.b)));
		int overlaps = 0, concealed = 0, exposed = 0;
		for (var i = 0; i < a.Length; i++) {
			// Only score colours far enough apart that the two tolerances cannot overlap.
			if (difference(a[i], darkPad[i]) > 4 || difference(b[i], darkBush[i]) > 4 || difference(a[i], b[i]) < 24) continue;
			overlaps++;
			if (difference(live[i], b[i]) <= 8) concealed++;
			if (difference(retail[i], a[i]) <= 8) exposed++;
		}
		camera.targetTexture = null;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found, key, order = pad.sortingOrder, cover = bush.sortingOrder, stock, overlaps, concealed, exposed });
	} finally {
		root.SetActive(false);
		UnityEngine.Object.Destroy(root);
		UnityEngine.Object.Destroy(pixels);
		RenderTexture.active = previous;
		RenderTexture.ReleaseTemporary(target);
	}
}))()
