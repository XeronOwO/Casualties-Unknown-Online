// recipe: body-detail
// args: subject=s phase=s
// returns: ok, frame, name, count, error
// Supplemental close-up of the actual scene in this client. Never zoom or move the game camera.
((System.Func<string>)(() => {
	var subject = {{s:subject}};
	var phase = {{s:phase}};
	var saves = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
	if (string.IsNullOrEmpty(saves) || !System.IO.Path.IsPathRooted(saves)
		|| !System.Text.RegularExpressions.Regex.IsMatch(phase, @"\A[a-z0-9-]{1,64}\z"))
	{
		return "{\"ok\":false,\"error\":\"missing-profile-or-invalid-phase\"}";
	}
	var view = Camera.main;
	var local = PlayerCamera.main ? PlayerCamera.main.body : null;
	if (!view || !local || (subject != "self" && subject != "peer" && subject != "pair"))
	{
		return "{\"ok\":false,\"error\":\"missing-rig-or-invalid-subject\"}";
	}
	// A mounted rider is parented to the carrier. Identify the driver on the body itself.
	var remote = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
		.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
	var rigs = new System.Collections.Generic.List<object>();
	var bounds = new Bounds();
	var points = 0;
	foreach (var body in UnityEngine.Object.FindObjectsOfType<Body>())
	{
		var self = body == local;
		if (!self && !body.GetComponent(remote))
		{
			continue;
		}
		if ((subject == "self" && !self) || (subject == "peer" && self))
		{
			continue;
		}
		var limbs = new System.Collections.Generic.List<object>();
		var held = new System.Collections.Generic.List<object>();
		foreach (var limb in body.limbs)
		{
			if (!limb)
			{
				continue;
			}
			var p = limb.transform.position;
			if (points++ == 0)
			{
				bounds = new Bounds(p, Vector3.zero);
			}
			bounds.Encapsulate(p);
			limbs.Add(new {
				name = limb.name, x = p.x, y = p.y, degrees = limb.transform.eulerAngles.z,
				bleed = limb.bleedAmount, blood = limb.furBloodAmount
			});
		}
		foreach (var slot in body.slots)
		{
			if (!slot || !slot.isHand)
			{
				continue;
			}
			foreach (var item in slot.GetComponentsInChildren<Item>(true))
			{
				if (!item || item.transform.parent != slot.transform)
				{
					continue;
				}
				var tr = item.transform;
				var anchor = slot.transform.position;
				held.Add(new {
					id = item.id, slot = slot.slot, x = tr.position.x, y = tr.position.y,
					handX = anchor.x, handY = anchor.y, offset = (tr.position - anchor).magnitude,
					angle = tr.localEulerAngles.z, worldAngle = tr.eulerAngles.z,
					scale = tr.lossyScale.x, visible = tr.gameObject.activeInHierarchy
				});
			}
		}
		rigs.Add(new {
			self, right = body.isRight, alive = body.alive, crouch = body.crouchAmount,
			x = body.transform.position.x, y = body.transform.position.y, limbs, held
		});
	}
	if (points == 0 || rigs.Count != (subject == "pair" ? 2 : 1))
	{
		return "{\"ok\":false,\"error\":\"missing-or-ambiguous-subject\"}";
	}
	const int side = 512;
	var previous = RenderTexture.active;
	var target = RenderTexture.GetTemporary(side, side, 24);
	var root = new GameObject("Acceptance rig detail");
	var pixels = new Texture2D(side, side, TextureFormat.RGB24, false);
	try
	{
		var camera = root.AddComponent<Camera>();
		camera.enabled = false;
		camera.CopyFrom(view);
		camera.targetTexture = target;
		camera.rect = new Rect(0, 0, 1, 1);
		camera.aspect = 1f;
		camera.orthographic = true;
		camera.orthographicSize = Mathf.Max(1.6f, Mathf.Max(bounds.extents.x, bounds.extents.y) + 2.1f);
		camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, view.transform.position.z);
		camera.transform.rotation = view.transform.rotation;
		camera.ResetWorldToCameraMatrix();
		camera.ResetProjectionMatrix();
		camera.Render();
		RenderTexture.active = target;
		pixels.ReadPixels(new Rect(0, 0, side, side), 0, 0, false);
		var scene = new {
			x = camera.transform.position.x, y = camera.transform.position.y, z = camera.transform.position.z,
			size = camera.orthographicSize, originalSize = view.orthographicSize, rigs
		};
		// Keep binary data and the limb arrays outside the evaluator's bounded reply.
		var directory = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(saves)), "body-details-" + System.Diagnostics.Process.GetCurrentProcess().Id));
		var frame = Time.frameCount;
		var name = phase + "-" + frame.ToString(System.Globalization.CultureInfo.InvariantCulture);
		var path = System.IO.Path.Combine(directory.FullName, name);
		var png = ImageConversion.EncodeToPNG(pixels);
		using (var output = System.IO.File.Open(path + ".png", System.IO.FileMode.CreateNew, System.IO.FileAccess.Write))
		{
			output.Write(png, 0, png.Length);
		}
		System.IO.File.WriteAllText(path + ".json", System.Text.Json.JsonSerializer.Serialize(scene));
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, frame, name, count = rigs.Count });
	}
	finally
	{
		RenderTexture.active = previous;
		root.SetActive(false);
		UnityEngine.Object.Destroy(root);
		UnityEngine.Object.Destroy(pixels);
		RenderTexture.ReleaseTemporary(target);
	}
}))()
