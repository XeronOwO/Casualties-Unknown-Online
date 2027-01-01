// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace SkinSyncMod;

/// <summary>解析皮肤目录下的 blood.json 自定义血液与粒子配置。</summary>
public static class BloodConfigLoader
{
	public class Config
	{
		public Color32? ParticleStartColor;
		public Color32? ParticleEndColor;
		public Color32[] RandomColors;
		public float? ParticleSize;
		public float? ParticleLifetime;
		public string FadeCurve;

		public Color32? BloodDark;
		public Color32? BloodLight;

		public bool? Glow;
		public float? GlowIntensity;

		public bool? Animated;
		public int? AnimFrames;
		public float? AnimFps;
	}

	/// <summary>从 JSON 文本解析血液配置，失败返回 null。</summary>
	public static Config Parse(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}

		try
		{
			var raw = JsonConvert.DeserializeObject<RawConfig>(text);
			if (raw == null)
			{
				return null;
			}

			return new Config
			{
				ParticleStartColor = ParseColor(raw.particleStartColor),
				ParticleEndColor = ParseColor(raw.particleEndColor),
				RandomColors = ParseColorList(raw.randomColors),
				ParticleSize = ClampFinite(raw.particleSize, 0.01f, 10f),
				ParticleLifetime = ClampFinite(raw.particleLifetime, 0.05f, 30f),
				FadeCurve = raw.fadeCurve,
				BloodDark = ParseColor(raw.bloodDark),
				BloodLight = ParseColor(raw.bloodLight),
				Glow = raw.glow,
				GlowIntensity = ClampFinite(raw.glowIntensity, 0f, 5f),
				Animated = raw.animated,
				AnimFrames = ClampInt(raw.animFrames, 1, 64),
				AnimFps = ClampFinite(raw.animFps, 0.5f, 120f),
			};
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("BloodConfig");
			return null;
		}
	}

	private static float? ClampFinite(float? val, float min, float max)
	{
		if (!val.HasValue)
		{
			return null;
		}

		var v = val.Value;
		if (float.IsNaN(v) || float.IsInfinity(v))
		{
			return null;
		}

		return Mathf.Clamp(v, min, max);
	}

	private static int? ClampInt(int? val, int min, int max)
	{
		return val.HasValue ? Mathf.Clamp(val.Value, min, max) : (int?)null;
	}

	private static Color32? ParseColor(int[] arr)
	{
		if (arr == null || arr.Length < 3)
		{
			return null;
		}

		var r = (byte)Mathf.Clamp(arr[0], 0, 255);
		var g = (byte)Mathf.Clamp(arr[1], 0, 255);
		var b = (byte)Mathf.Clamp(arr[2], 0, 255);
		var a = arr.Length >= 4 ? (byte)Mathf.Clamp(arr[3], 0, 255) : (byte)255;
		return new Color32(r, g, b, a);
	}

	private static Color32[] ParseColorList(int[][] arrs)
	{
		if (arrs == null || arrs.Length == 0)
		{
			return null;
		}

		var list = new List<Color32>();
		foreach (var arr in arrs)
		{
			var c = ParseColor(arr);
			if (c.HasValue)
			{
				list.Add(c.Value);
			}
		}
		return list.Count > 0 ? list.ToArray() : null;
	}

	private class RawConfig
	{
#pragma warning disable CS0649
		public int[] particleStartColor;
		public int[] particleEndColor;
		public int[][] randomColors;
		public float? particleSize;
		public float? particleLifetime;
		public string fadeCurve;
		public int[] bloodDark;
		public int[] bloodLight;
		public bool? glow;
		public float? glowIntensity;
		public bool? animated;
		public int? animFrames;
		public float? animFps;
#pragma warning restore CS0649
	}
}
