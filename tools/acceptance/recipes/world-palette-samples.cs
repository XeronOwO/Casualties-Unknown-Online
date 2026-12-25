// recipe: world-palette-samples
// args: none
// serves: world-palette
// returns: ok, samples, error
// Run the player's own material on known linear pixels without touching the scene.
((System.Func<string>)(() => {
	Material material = null;
	foreach (var candidate in UnityEngine.Resources.FindObjectsOfTypeAll<Material>()) {
		if (candidate.name == "CUO world colours") material = candidate;
	}
	if (!material) return "{\"ok\":false,\"error\":\"missing-world-material\"}";
	var original = RenderTexture.active;
	var values = new Color[] { Color.black, Color.white, Color.red, Color.green, Color.blue,
		new Color(0.01f, 0.01f, 0.01f), new Color(0.22f, 0.035f, 0.025f), new Color(0.035f, 0.1f, 0.255f),
		new Color(0.0003f,0.0003f,0.0003f), new Color(0.001f,0.001f,0.001f),
		new Color(0.002f,0.002f,0.002f), new Color(0.003f,0.003f,0.003f),
		new Color(0.005f,0.005f,0.005f), new Color(0.008f,0.008f,0.008f),
		new Color(0.18f,0.18f,0.18f), new Color(0.5f,0.5f,0.5f) };
	var target = RenderTexture.GetTemporary(values.Length, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
	var pixels = new Texture2D(values.Length, 1, TextureFormat.RGBAFloat, false, true);
	var command = new UnityEngine.Rendering.CommandBuffer();
	try {
		pixels.SetPixels(values);
		pixels.Apply();
		var data = new MaterialPropertyBlock();
		data.SetTexture("_BlitTexture", pixels);
		data.SetVector("_BlitScaleBias", new Vector4(1,1,0,0));
		command.SetRenderTarget(target);
		command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, data);
		Graphics.ExecuteCommandBuffer(command);
		RenderTexture.active = target;
		pixels.ReadPixels(new Rect(0,0,values.Length,1), 0, 0, false);
		var samples = new System.Collections.Generic.List<object>();
		for (var i = 0; i < values.Length; i++) {
			var x = values[i];
			var y = pixels.GetPixel(i, 0);
			samples.Add(new { input = new float[] { x.r,x.g,x.b }, output = new float[] { y.r,y.g,y.b } });
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, samples });
	} finally {
		RenderTexture.active = original;
		command.Release();
		UnityEngine.Object.Destroy(pixels);
		RenderTexture.ReleaseTemporary(target);
	}
}))()
