// recipe: world-backdrop
// args: x=n y=n
// serves: world-backdrop
// returns: ok, ready, depth, x, y, front, overlay, sky, rain, sprite, tint, local, field, holes, visible, covered, rgb, pose, exposure
// Isolate the actual chunk and wall hole on a temporary camera. A colour
// control renders the same spot without editing the world.
((System.Func<string>)(() => {
	var w = WorldGeneration.world;
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
	if (w == null || w.generatingWorld || !w.worldExists || (bool)typeof(WorldGeneration).GetField("doingRegen", fields).GetValue(w) || w.backgrounds.Count == 0)
		return "{\"ok\":true,\"ready\":false}";
	// Skip the native fade on entry. It ramps independently on each camera.
	var exposure = PlayerCamera.main.mainScreenPass.GetFloat("_BrightMult");
	if (w.biomeDepth == 0 && exposure < 0.999f)
		return "{\"ok\":true,\"ready\":false}";
	var sky = w.skyMaterial;
	var p = new Vector2Int((int){{n:x}}, (int){{n:y}});
	var choose = p.x < 0;
	var holes = 0;
	SpriteRenderer hole = null;
	var best = float.MaxValue;
	foreach (var candidate in w.worldGrid.GetComponentsInChildren<SpriteRenderer>(true)) {
		if (candidate.sharedMaterial != sky || candidate.sprite == null) continue;
		holes++;
		var pos = candidate.transform.position;
		var cell = w.WorldToBlockPos(pos);
		if (w.GetBlock(cell) != 0 || (!choose && cell != p) || pos.sqrMagnitude >= best) continue;
		best = pos.sqrMagnitude;
		p = cell;
		hole = candidate;
	}
	if (p.x < 0) {
		p = w.WorldToBlockPos(PlayerCamera.main.body.transform.position);
		for (int i = 0; i < 16 && w.GetBlock(p) != 0; i++) p.y++;
	}
	var chunk = w.GetClosestChunk(p);
	var back = chunk.transform.Find("ChunkBack").GetComponent<SpriteRenderer>();
	var overlay = chunk.transform.Find("CUO background blocks");
	var blocked = overlay != null && overlay.GetComponent<UnityEngine.Tilemaps.Tilemap>().HasTile(
		new Vector3Int(p.x % WorldGeneration.CHUNKSIZE - w.HALFCHUNKSIZE, p.y % WorldGeneration.CHUNKSIZE - w.HALFCHUNKSIZE, 0));
	var visible = 0;
	var covered = 0;
	string rgb = "";
	if (hole != null) {
		var root = new GameObject("Backdrop sample");
		var target = RenderTexture.GetTemporary(96, 96, 24);
		var previous = RenderTexture.active;
		var pixels = new Texture2D(96, 96, TextureFormat.RGBA32, false);
		var control = new Material(sky);
		var copySky = new Material(sky);
		try {
			var cam = root.AddComponent<Camera>();
			cam.enabled = false;
			cam.allowHDR = false;
			cam.allowMSAA = false;
			cam.orthographic = true;
			cam.orthographicSize = Mathf.Max(1f, Vector3.Scale(hole.sprite.bounds.extents, hole.transform.lossyScale).magnitude);
			cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = Color.black;
			cam.cullingMask = 1 << 31;
			cam.targetTexture = target;
			cam.transform.position = hole.transform.position + Vector3.back * 20f;
			System.Func<SpriteRenderer, SpriteRenderer> copy = source => {
				var obj = new GameObject("Layer");
				obj.layer = 31;
				obj.transform.SetParent(root.transform, false);
				obj.transform.position = source.transform.position;
				obj.transform.rotation = source.transform.rotation;
				obj.transform.localScale = source.transform.lossyScale;
				var sprite = obj.AddComponent<SpriteRenderer>();
				sprite.sprite = source.sprite;
				sprite.drawMode = source.drawMode;
				sprite.size = source.size;
				sprite.color = source.color;
				sprite.sharedMaterial = source.sharedMaterial;
				sprite.sortingLayerID = source.sortingLayerID;
				sprite.sortingOrder = source.sortingOrder;
				return sprite;
			};
			copy(back);
			var opening = copy(hole);
			opening.sharedMaterial = copySky;
			System.Func<Color32[]> draw = () => {
				cam.Render();
				RenderTexture.active = target;
				pixels.ReadPixels(new Rect(0, 0, 96, 96), 0, 0, false);
				return pixels.GetPixels32();
			};
			draw(); // let both renderers settle on the off-screen camera
			var displayed = draw();
			opening.enabled = false;
			var wall = draw();
			opening.enabled = true;
			opening.sharedMaterial = control;
			control.SetColor("_TopColor", Color.magenta);
			var changed = draw();
			long r = 0, g = 0, b = 0;
			for (var i = 0; i < displayed.Length; i++) {
				var xy = cam.ViewportToWorldPoint(new Vector3((i % 96 + 0.5f) / 96, (i / 96 + 0.5f) / 96, 20f));
				if (w.GetBlock(w.WorldToBlockPos(xy)) != 0) continue;
				var c = displayed[i];
				if (Mathf.Abs(c.g - changed[i].g) > 5 || Mathf.Abs(c.b - changed[i].b) > 5 || Mathf.Abs(c.r - changed[i].r) > 5) {
					visible++;
					r += c.r; g += c.g; b += c.b;
				}
				else if (c.Equals(wall[i]) && c.a == 255) covered++;
			}
			if (visible > 0) rgb = (r / visible) + "/" + (g / visible) + "/" + (b / visible);
			cam.targetTexture = null;
		} finally {
			root.SetActive(false);
			UnityEngine.Object.Destroy(root);
			UnityEngine.Object.Destroy(pixels);
			UnityEngine.Object.Destroy(control);
			UnityEngine.Object.Destroy(copySky);
			RenderTexture.active = previous;
			RenderTexture.ReleaseTemporary(target);
		}
	}
	return Newtonsoft.Json.JsonConvert.SerializeObject(new {
		ok = true, ready = true, depth = w.biomeDepth, x = p.x, y = p.y, front = w.GetBlock(p), overlay = blocked,
		sky = ColorUtility.ToHtmlStringRGBA(sky.GetColor("_TopColor")), rain = sky.GetFloat("_RainIntensity"),
		sprite = back.sprite.name, tint = ColorUtility.ToHtmlStringRGBA(back.color), local = ColorUtility.ToHtmlStringRGBA(w.GetBackgroundColor()),
		field = ColorUtility.ToHtmlStringRGBA((Color)typeof(WorldGeneration).GetField("skyColor", fields).GetValue(w)),
		holes, visible, covered, rgb, exposure, pose = hole == null ? "" : hole.transform.position.ToString() + "/" + hole.transform.eulerAngles.z + "/" + hole.color.ToString()
	});
}))()
