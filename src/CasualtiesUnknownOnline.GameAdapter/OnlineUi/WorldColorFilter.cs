using System;
using System.Collections;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Configuration;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>
/// Apply a pointwise colour map after the game's lighting, visibility mask, biome grading and
/// damage passes. URP's renderer is shared, so lend it our pass only for the player camera.
/// The original materials, volumes, sprites and lights are never changed.
/// </summary>
internal sealed class WorldColorFilter(WorldPalettePreference preference, ILogger<WorldColorFilter> log) : ICuoService
{
	private WorldPalette _palette;
	private Camera? _camera;
	private IList? _features;
	private ScriptableObject? _pass;
	private Material? _material;
	private Texture2D? _lookup;
	private bool _attached;

	public void Initialize()
	{
	}

	public void Start() => Update();

	public void Update()
	{
		var choice = preference.Current;
		if (_palette == choice)
		{
			return;
		}

		Release();
		_palette = choice;
		preference.Unavailable = false;
		if (choice != WorldPalette.Original)
		{
			RenderPipelineManager.beginCameraRendering += BeginCamera;
			RenderPipelineManager.endCameraRendering += EndCamera;
		}
	}

	private void BeginCamera(ScriptableRenderContext context, Camera camera)
	{
		var player = PlayerCamera.main;
		if (!player || !camera || camera.gameObject != player.gameObject)
		{
			return;
		}

		try
		{
			if (_camera != camera || !_pass)
			{
				DestroyPass();
				CreatePass(camera);
			}

			if (!_attached)
			{
				_features!.Add(_pass);
				_attached = true;
			}
		}
		catch (Exception ex)
		{
			Release();
			preference.Unavailable = true;
			log.LogWarning(ex, "[WorldPalette] Could not apply {Palette}. Keeping the original game view.", _palette);
		}
	}

	private void EndCamera(ScriptableRenderContext context, Camera camera)
	{
		if (camera == _camera)
		{
			Detach();
		}
	}

	private void CreatePass(Camera camera)
	{
		// The installed game owns URP. Resolve its types only on opt-in, as with Light2D.
		var data = camera.GetComponent("UniversalAdditionalCameraData");
		var renderer = Traverse.Create(data).Property("scriptableRenderer").GetValue();
		_features = Traverse.Create(renderer).Property("rendererFeatures").GetValue<IList>()
			?? throw new InvalidOperationException("The player camera has no URP renderer feature list.");
		var type = data.GetType().Assembly.GetType("FullScreenPassRendererFeature", throwOnError: true)!;
		var shader = Shader.Find("Hidden/Universal Render Pipeline/UberPost");
		if (!shader || !shader.isSupported || QualitySettings.activeColorSpace != ColorSpace.Linear)
		{
			throw new InvalidOperationException("The linear URP colour pass is unavailable.");
		}

		// Hardware bilinear weights have finite precision. With just two stops the game GPU
		// rounded 0.01 grey to 0.01172 green. Use 32 intervals per channel, including both ends.
		const int side = 33;
		const int width = side * side;
		_lookup = new Texture2D(width, side, TextureFormat.RGBAFloat, false, true)
		{
			name = "CUO world palette",
			filterMode = FilterMode.Bilinear,
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.HideAndDontSave,
		};
		// URP stores a 3D LUT as horizontal blue slices with red across and green up.
		var pixels = new Color[width * side];
		for (var i = 0; i < pixels.Length; i++)
		{
			const float step = 1f / (side - 1);
			var rgb = WorldColors.Map(_palette, i % side * step, i / width * step, i / side % side * step);
			pixels[i] = new Color(rgb.R, rgb.G, rgb.B);
		}
		_lookup.SetPixels(pixels);
		_lookup.Apply(false, true);

		// A separate instance uses only the linear lookup. Neither the game's user LUT
		// (before biome grading in LDR) nor its exposure, bloom or vignette run again.
		_material = new Material(shader) { name = "CUO world colours", hideFlags = HideFlags.HideAndDontSave };
		_material.SetTexture("_InternalLut", _lookup);
		_material.SetVector("_Lut_Params", new Vector4(1f / width, 1f / side, side - 1, 1f));
		_material.SetVector("_UserLut_Params", Vector4.zero);
		_material.SetVector("_Vignette_Params2", Vector4.zero);

		_pass = ScriptableObject.CreateInstance(type);
		_pass.name = "CUO world colours";
		_pass.hideFlags = HideFlags.HideAndDontSave;
		var injection = type.GetField("injectionPoint");
		injection.SetValue(_pass, Enum.Parse(injection.FieldType, "AfterRenderingPostProcessing"));
		type.GetField("fetchColorBuffer").SetValue(_pass, true);
		type.GetField("passMaterial").SetValue(_pass, _material);
		_camera = camera;
		log.LogInformation("[WorldPalette] Applied {Palette} after game view effects.", _palette);
	}

	private void Detach()
	{
		if (_attached)
		{
			_features!.Remove(_pass);
			_attached = false;
		}
	}

	private void DestroyPass()
	{
		Detach();
		_features = null;
		_camera = null;
		if (_pass)
		{
			(_pass as IDisposable)?.Dispose();
			Object.Destroy(_pass);
		}
		_pass = null;
		Object.Destroy(_material);
		Object.Destroy(_lookup);
		_material = null;
		_lookup = null;
	}

	private void Release()
	{
		RenderPipelineManager.beginCameraRendering -= BeginCamera;
		RenderPipelineManager.endCameraRendering -= EndCamera;
		DestroyPass();
	}

	public void Stop()
	{
		Release();
		_palette = WorldPalette.Original;
	}

	public void Dispose() => Stop();
}
