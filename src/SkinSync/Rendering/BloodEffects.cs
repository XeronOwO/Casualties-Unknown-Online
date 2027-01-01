// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using UnityEngine;
using UnityEngine.Rendering;

using static SkinSyncMod.BloodAttacher;

namespace SkinSyncMod;

internal static class BloodEffects
{
	internal static void ApplyToLimb(Limb limb, BloodConfigLoader.Config cfg, Texture2D customTex, Texture2D limbBloodTex)
	{
		if (limb == null)
		{
			return;
		}

		ApplyToParticle(_bleedField?.GetValue(limb) as ParticleSystem, cfg, customTex, persistent: true);
		ApplyToParticle(_waterBleedField?.GetValue(limb) as ParticleSystem, cfg, customTex, persistent: true);

		// 仅修改已完成 Awake 实例化独立材质的 Limb，避免污染未唤醒实例引用的共享默认材质。
		var mat = _limbMatField?.GetValue(limb) as Material;
		if (mat == null)
		{
			return;
		}

		if (!mat.HasProperty("_BloodDark") || !mat.HasProperty("_BloodLight"))
		{
			if (!_warnedMissingShaderProp)
			{
				_warnedMissingShaderProp = true;
				SkinDiagnostics.Warn("BloodAttacher");
			}
			return;
		}

		var hasBloodTexProp = mat.HasProperty(LimbBloodProp);
		var matId = mat.GetInstanceID();
		if (!_origLimbBlood.ContainsKey(matId))
		{
			_origLimbBlood[matId] = (mat.GetColor("_BloodDark"), mat.GetColor("_BloodLight"));
		}

		if (hasBloodTexProp && !_origBloodTex.ContainsKey(matId))
		{
			_origBloodTex[matId] = mat.GetTexture(LimbBloodProp) as Texture2D;
		}

		var orig = _origLimbBlood[matId];
		mat.SetColor("_BloodDark", orig.dark);
		mat.SetColor("_BloodLight", orig.light);
		if (hasBloodTexProp && _origBloodTex.TryGetValue(matId, out var origTex) && origTex != null)
		{
			mat.SetTexture(LimbBloodProp, origTex);
		}

		if (cfg == null)
		{
			return;
		}

		var darkSrc = cfg.BloodDark ?? cfg.ParticleEndColor ?? cfg.ParticleStartColor;
		var lightSrc = cfg.BloodLight ?? cfg.ParticleStartColor ?? cfg.ParticleEndColor;
		if (darkSrc.HasValue)
		{
			Color c = darkSrc.Value;
			c.a = 1f;
			mat.SetColor("_BloodDark", c);
		}
		if (lightSrc.HasValue)
		{
			Color c = lightSrc.Value;
			c.a = 1f;
			mat.SetColor("_BloodLight", c);
		}

		if (!hasBloodTexProp)
		{
			return;
		}

		if (limbBloodTex != null)
		{
			mat.SetTexture(LimbBloodProp, limbBloodTex);
		}
		else
		{
			ApplyBloodTexture(mat, matId, darkSrc, lightSrc);
		}
	}

	private static void ApplyBloodTexture(Material mat, int matId, Color32? darkSrc, Color32? lightSrc)
	{
		if (!darkSrc.HasValue && !lightSrc.HasValue)
		{
			return;
		}

		var dark = darkSrc.HasValue ? (Color)darkSrc.Value : (Color)lightSrc.Value;
		var light = lightSrc.HasValue ? (Color)lightSrc.Value : dark;
		dark.a = 1f;
		light.a = 1f;

		var darkHex = ColorUtility.ToHtmlStringRGBA(dark);
		var lightHex = ColorUtility.ToHtmlStringRGBA(light);

		if (!_origBloodTex.TryGetValue(matId, out var src) || src == null)
		{
			src = mat.GetTexture(LimbBloodProp) as Texture2D;
			if (src != null)
			{
				_origBloodTex[matId] = src;
			}
		}
		if (src == null)
		{
			var solidKey = "solid|" + darkHex;
			if (!_recoloredBlood.TryGetValue(solidKey, out var solid) || solid == null)
			{
				solid = BuildSolidTexture(dark);
				_recoloredBlood[solidKey] = solid;
			}
			if (solid != null)
			{
				mat.SetTexture(LimbBloodProp, solid);
			}

			return;
		}

		var key = src.GetInstanceID() + "|" + darkHex + "|" + lightHex;
		if (!_recoloredBlood.TryGetValue(key, out var tex) || tex == null)
		{
			tex = RecolorLimbBlood(src, dark, light);
			_recoloredBlood[key] = tex;
		}
		if (tex != null)
		{
			mat.SetTexture(LimbBloodProp, tex);
		}
	}

	private static Texture2D BuildSolidTexture(Color color)
	{
		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
		{
			filterMode = FilterMode.Point,
			hideFlags = HideFlags.HideAndDontSave,
		};
		tex.SetPixels(new[] { color, color, color, color });
		tex.Apply();
		return tex;
	}

	private static Texture2D RecolorLimbBlood(Texture2D src, Color dark, Color light)
	{
		if (src == null)
		{
			return null;
		}

		var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
		var prev = RenderTexture.active;
		Texture2D tex;
		try
		{
			Graphics.Blit(src, rt);
			RenderTexture.active = rt;
			tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
			{
				filterMode = src.filterMode,
				hideFlags = HideFlags.HideAndDontSave,
			};
			tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
		}
		finally
		{
			RenderTexture.active = prev;
			RenderTexture.ReleaseTemporary(rt);
		}

		var px = tex.GetPixels();
		for (var i = 0; i < px.Length; i++)
		{
			var lum = px[i].r * 0.4f + px[i].g * 0.5f + px[i].b * 0.1f;
			var c = Color.Lerp(dark, light, lum);
			c.a = px[i].a;
			px[i] = c;
		}
		tex.SetPixels(px);
		tex.Apply();
		return tex;
	}

	internal static void ApplyNoseBleed(FacialExpression face, BloodConfigLoader.Config cfg, Texture2D noseTex)
	{
		if (face == null)
		{
			return;
		}

		var sr = face.nosebleedSprite;
		if (sr == null)
		{
			return;
		}

		var id = sr.GetInstanceID();
		if (!_origNoseSprite.ContainsKey(id))
		{
			_origNoseSprite[id] = sr.sprite;
		}

		var orig = _origNoseSprite[id];
		if (orig == null)
		{
			return;
		}

		sr.sprite = orig;
		if (cfg == null)
		{
			return;
		}

		if (noseTex != null)
		{
			var customKey = "custom|" + orig.GetInstanceID() + "|" + noseTex.GetInstanceID();
			if (!_recoloredNose.TryGetValue(customKey, out var customSpr) || customSpr == null)
			{
				customSpr = BuildSpriteLike(orig, noseTex);
				_recoloredNose[customKey] = customSpr;
			}
			sr.sprite = customSpr;
			return;
		}

		var darkSrc = cfg.BloodDark ?? cfg.ParticleEndColor ?? cfg.ParticleStartColor;
		var lightSrc = cfg.BloodLight ?? cfg.ParticleStartColor ?? cfg.ParticleEndColor;
		if (!darkSrc.HasValue && !lightSrc.HasValue)
		{
			return;
		}

		var dark = darkSrc.HasValue ? (Color)darkSrc.Value : (Color)lightSrc.Value;
		var light = lightSrc.HasValue ? (Color)lightSrc.Value : dark;
		dark.a = 1f;
		light.a = 1f;
		var key = orig.GetInstanceID() + "|" + ColorUtility.ToHtmlStringRGBA(dark) + "|" + ColorUtility.ToHtmlStringRGBA(light);
		if (!_recoloredNose.TryGetValue(key, out var spr) || spr == null)
		{
			var rtex = orig.texture != null ? RecolorLimbBlood(orig.texture, dark, light) : null;
			if (rtex == null)
			{
				// Never cache a stock sprite among resources owned by the mod.
				sr.sprite = orig;
				return;
			}
			spr = BuildSpriteLike(orig, rtex);
			_recoloredNose[key] = spr;
		}
		sr.sprite = spr;
	}

	private static Sprite BuildSpriteLike(Sprite reference, Texture2D tex)
	{
		if (reference == null || tex == null)
		{
			return reference;
		}

		var pivot = new Vector2(
			reference.rect.width > 0 ? reference.pivot.x / reference.rect.width : 0.5f,
			reference.rect.height > 0 ? reference.pivot.y / reference.rect.height : 0.5f);
		var spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, reference.pixelsPerUnit);
		spr.name = reference.name;
		spr.hideFlags = HideFlags.HideAndDontSave;
		return spr;
	}

	internal static void ApplyToParticle(ParticleSystem ps, BloodConfigLoader.Config cfg, Texture2D customTex, bool persistent)
	{
		if (ps == null)
		{
			return;
		}

		var main = ps.main;
		var renderer = ps.GetComponent<ParticleSystemRenderer>();
		var baseMat = renderer != null ? renderer.sharedMaterial : null;

		if (persistent)
		{
			var psId = ps.GetInstanceID();
			if (!_origParticles.TryGetValue(psId, out var origState))
			{
				origState = new ParticleState
				{
					StartColor = main.startColor,
					StartSize = main.startSize,
					StartLifetime = main.startLifetime,
					ColorOverLifetimeEnabled = ps.colorOverLifetime.enabled,
					ColorOverLifetimeColor = ps.colorOverLifetime.color,
					TextureSheetEnabled = ps.textureSheetAnimation.enabled,
					RendererMaterial = baseMat,
				};
				_origParticles[psId] = origState;
			}

			main.startColor = origState.StartColor;
			main.startSize = origState.StartSize;
			main.startLifetime = origState.StartLifetime;
			var colOrig = ps.colorOverLifetime;
			colOrig.enabled = origState.ColorOverLifetimeEnabled;
			colOrig.color = origState.ColorOverLifetimeColor;
			var tsaOrig = ps.textureSheetAnimation;
			tsaOrig.enabled = origState.TextureSheetEnabled;
			if (renderer != null && origState.RendererMaterial != null)
			{
				renderer.sharedMaterial = origState.RendererMaterial;
				baseMat = origState.RendererMaterial;
			}

			if (cfg == null)
			{
				return;
			}
		}
		else if (cfg == null)
		{
			return;
		}

		if (customTex != null)
		{
			main.startColor = Color.white;
		}
		else if (cfg.RandomColors != null && cfg.RandomColors.Length > 0)
		{
			main.startColor = new ParticleSystem.MinMaxGradient(BuildRandomGradient(cfg.RandomColors))
			{
				mode = ParticleSystemGradientMode.RandomColor,
			};
		}
		else if (cfg.ParticleStartColor.HasValue)
		{
			main.startColor = cfg.ParticleEndColor.HasValue
				? new ParticleSystem.MinMaxGradient((Color)cfg.ParticleStartColor.Value, (Color)cfg.ParticleEndColor.Value)
				{ mode = ParticleSystemGradientMode.TwoColors }
				: (ParticleSystem.MinMaxGradient)(Color)cfg.ParticleStartColor.Value;
		}

		if (cfg.ParticleSize.HasValue)
		{
			main.startSize = cfg.ParticleSize.Value;
		}

		if (cfg.ParticleLifetime.HasValue)
		{
			main.startLifetime = cfg.ParticleLifetime.Value;
		}

		if (!string.IsNullOrEmpty(cfg.FadeCurve))
		{
			var col = ps.colorOverLifetime;
			col.enabled = true;
			var grad = new Gradient();
			grad.SetKeys(
				new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
				BuildAlphaKeys(cfg.FadeCurve));
			col.color = new ParticleSystem.MinMaxGradient(grad);
		}

		var glow = cfg.Glow ?? false;
		if (renderer != null && baseMat != null && (customTex != null || glow))
		{
			renderer.sharedMaterial = GetOrCreateParticleMaterial(baseMat, customTex, glow);
		}

		if (glow && (cfg.GlowIntensity ?? 1f) > 1f && main.startColor.mode == ParticleSystemGradientMode.Color)
		{
			var baseColor = main.startColor.color;
			var gi = cfg.GlowIntensity.Value;
			main.startColor = new Color(
				Mathf.Min(1f, baseColor.r * gi),
				Mathf.Min(1f, baseColor.g * gi),
				Mathf.Min(1f, baseColor.b * gi),
				baseColor.a);
		}

		if ((cfg.Animated ?? false) && (cfg.AnimFrames ?? 1) > 1)
		{
			var tsa = ps.textureSheetAnimation;
			tsa.enabled = true;
			tsa.numTilesX = Mathf.Max(1, cfg.AnimFrames.Value);
			tsa.numTilesY = 1;
			var fps = Mathf.Max(0.5f, cfg.AnimFps ?? 8f);
			var lifetime = main.startLifetime.constant > 0f ? main.startLifetime.constant : 1f;
			tsa.cycleCount = Mathf.Max(1, Mathf.RoundToInt(fps * lifetime));
			tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
		}
	}

	private static Material GetOrCreateParticleMaterial(Material baseMat, Texture2D customTex, bool glow)
	{
		var texId = customTex != null ? customTex.GetInstanceID() : 0;
		var key = baseMat.GetInstanceID() + "|" + texId + "|" + (glow ? "1" : "0");
		if (_particleMats.TryGetValue(key, out var mat) && mat != null)
		{
			if (customTex != null && mat.mainTexture != customTex)
			{
				mat.mainTexture = customTex;
			}

			return mat;
		}

		mat = new Material(baseMat) { hideFlags = HideFlags.HideAndDontSave };
		if (customTex != null)
		{
			mat.mainTexture = customTex;
		}

		if (glow)
		{
			mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
			mat.SetInt("_DstBlend", (int)BlendMode.One);
		}
		_particleMats[key] = mat;
		return mat;
	}

	private static Gradient BuildRandomGradient(Color32[] colors)
	{
		var g = new Gradient { mode = GradientMode.Fixed };
		var n = Mathf.Min(colors.Length, 8);
		var ck = new GradientColorKey[n];
		var ak = new GradientAlphaKey[n];
		for (var i = 0; i < n; i++)
		{
			var t = n == 1 ? 1f : (float)(i + 1) / n;
			ck[i] = new GradientColorKey(new Color(colors[i].r / 255f, colors[i].g / 255f, colors[i].b / 255f), t);
			ak[i] = new GradientAlphaKey(colors[i].a / 255f, t);
		}
		g.SetKeys(ck, ak);
		return g;
	}

	private static GradientAlphaKey[] BuildAlphaKeys(string curve)
	{
		switch (curve)
		{
			case "constant":
				return new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
			case "easeOut":
				return new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) };
			case "blink":
				return new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) };
			default:
				return new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) };
		}
	}
}
