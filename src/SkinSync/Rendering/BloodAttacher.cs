// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

using static SkinSyncMod.BloodEffects;

namespace SkinSyncMod;

/// <summary>按皮肤 blood.json 配置替换角色肢体血迹颜色、流血粒子、鼻血与呕血表现。</summary>
public static class BloodAttacher
{
	internal const string LimbBloodProp = "_SampleTexture2D_722a3646334c45d58299ef3dd9fd21be_Texture_1_Texture2D";

	internal static readonly FieldInfo _bleedField =
		typeof(Limb).GetField("bleedPart", BindingFlags.NonPublic | BindingFlags.Instance);
	internal static readonly FieldInfo _waterBleedField =
		typeof(Limb).GetField("waterBleedPart", BindingFlags.NonPublic | BindingFlags.Instance);
	internal static readonly FieldInfo _limbMatField =
		typeof(Limb).GetField("mat", BindingFlags.NonPublic | BindingFlags.Instance);

	private static bool _reflectionChecked;
	internal static bool _warnedMissingShaderProp;

	private static readonly Dictionary<string, BloodConfigLoader.Config> _cfgCache
		= new Dictionary<string, BloodConfigLoader.Config>(StringComparer.Ordinal);
	private static readonly HashSet<string> _noBloodSkins
		= new HashSet<string>(StringComparer.Ordinal);
	private static readonly Dictionary<string, Texture2D> _texCache
		= new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
	private static readonly HashSet<GameObject> _modifiedObjects
		= new HashSet<GameObject>();

	internal static readonly Dictionary<int, (Color dark, Color light)> _origLimbBlood
		= new Dictionary<int, (Color dark, Color light)>();
	internal static readonly Dictionary<int, Texture2D> _origBloodTex
		= new Dictionary<int, Texture2D>();
	internal static readonly Dictionary<int, ParticleState> _origParticles
		= new Dictionary<int, ParticleState>();
	internal static readonly Dictionary<int, Sprite> _origNoseSprite
		= new Dictionary<int, Sprite>();

	internal static readonly Dictionary<string, Texture2D> _recoloredBlood
		= new Dictionary<string, Texture2D>(StringComparer.Ordinal);
	internal static readonly Dictionary<string, Sprite> _recoloredNose
		= new Dictionary<string, Sprite>(StringComparer.Ordinal);
	internal static readonly Dictionary<string, Material> _particleMats
		= new Dictionary<string, Material>(StringComparer.Ordinal);

	internal struct ParticleState
	{
		public ParticleSystem.MinMaxGradient StartColor;
		public ParticleSystem.MinMaxCurve StartSize;
		public ParticleSystem.MinMaxCurve StartLifetime;
		public bool ColorOverLifetimeEnabled;
		public ParticleSystem.MinMaxGradient ColorOverLifetimeColor;
		public bool TextureSheetEnabled;
		public Material RendererMaterial;
	}

	private static void EnsureReflectionChecked()
	{
		if (_reflectionChecked)
		{
			return;
		}

		_reflectionChecked = true;
		if (_bleedField == null || _waterBleedField == null || _limbMatField == null)
		{
			SkinDiagnostics.Warn("BloodAttacher");
		}
	}

	private static void MarkHostModified(Transform childTf)
	{
		if (childTf == null)
		{
			return;
		}

		var body = childTf.GetComponentInParent<Body>();
		if (body == null)
		{
			return;
		}

		_modifiedObjects.Add(body.gameObject);
		if (body.transform.parent != null)
		{
			_modifiedObjects.Add(body.transform.parent.gameObject);
		}
	}

	/// <summary>场景切换时清空原版血液基线字典与已修改角色登记表。</summary>
	internal static void OnSceneChanged()
	{
		_origLimbBlood.Clear();
		_origBloodTex.Clear();
		_origParticles.Clear();
		_origNoseSprite.Clear();
		_modifiedObjects.Clear();
	}

	/// <summary>对指定角色应用自定义血液配置；无配置或未启用时恢复原版血液表现。</summary>
	public static void Apply(GameObject playerObj, string characterName)
	{
		if (playerObj == null || string.IsNullOrEmpty(characterName))
		{
			return;
		}

		if (!BloodRenderConfig.Enabled)
		{
			Restore(playerObj);
			return;
		}

		EnsureReflectionChecked();
		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body == null)
		{
			return;
		}

		TryGetBloodConfig(characterName, out var cfg);
		if (cfg == null)
		{
			Restore(playerObj);
			return;
		}

		_modifiedObjects.Add(playerObj);
		var customTex = GetCachedBloodTexture(characterName, "Blood/BloodParticle.png");
		var limbBloodTex = GetCachedBloodTexture(characterName, "Blood/limbBlood.png");
		var noseTex = GetCachedBloodTexture(characterName, "Blood/nosebleed.png");

		foreach (var limb in body.GetComponentsInChildren<Limb>(true))
		{
			ApplyToLimb(limb, cfg, customTex, limbBloodTex);
		}

		foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
		{
			ApplyNoseBleed(face, cfg, noseTex);
		}

		BloodVomitWatcher watcher = null;
		foreach (var w in playerObj.GetComponents<BloodVomitWatcher>())
		{
			if (w != null && !w.IsDisposed) { watcher = w; break; }
		}
		if (watcher == null)
		{
			watcher = playerObj.AddComponent<BloodVomitWatcher>();
		}

		watcher.enabled = true;
		watcher.Configure(body, characterName);
	}

	/// <summary>将已修改过自定义血液的角色恢复为游戏原版血液表现。</summary>
	public static void Restore(GameObject playerObj)
	{
		if (playerObj == null)
		{
			return;
		}

		_modifiedObjects.RemoveWhere(go => go == null);
		if (!_modifiedObjects.Remove(playerObj))
		{
			return;
		}

		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body != null)
		{
			_modifiedObjects.Remove(body.gameObject);
			foreach (var limb in body.GetComponentsInChildren<Limb>(true))
			{
				ApplyToLimb(limb, null, null, null);
			}
		}

		foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
		{
			ApplyNoseBleed(face, null, null);
		}

		foreach (var w in playerObj.GetComponents<BloodVomitWatcher>())
		{
			if (w == null)
			{
				continue;
			}

			w.MarkDisposed();
			Object.Destroy(w);
		}
	}

	/// <summary>清空血液配置缓存并释放未被活跃粒子引用的动态贴图与材质资源。</summary>
	public static void ClearCaches()
	{
		_cfgCache.Clear();
		_noBloodSkins.Clear();

		foreach (var kv in _recoloredBlood)
		{
			if (kv.Value != null)
			{
				Object.Destroy(kv.Value);
			}
		}
		_recoloredBlood.Clear();

		var origNoseSprites = new HashSet<Sprite>();
		var origNoseTextures = new HashSet<Texture2D>();
		foreach (var origSpr in _origNoseSprite.Values)
		{
			if (origSpr == null)
			{
				continue;
			}

			origNoseSprites.Add(origSpr);
			if (origSpr.texture != null)
			{
				origNoseTextures.Add(origSpr.texture);
			}
		}

		foreach (var kv in _recoloredNose)
		{
			if (kv.Value == null)
			{
				continue;
			}

			if (!kv.Key.StartsWith("custom|", StringComparison.Ordinal)
				&& kv.Value.texture != null
				&& !origNoseTextures.Contains(kv.Value.texture))
			{
				Object.Destroy(kv.Value.texture);
			}
			if (!origNoseSprites.Contains(kv.Value))
			{
				Object.Destroy(kv.Value);
			}
		}
		_recoloredNose.Clear();

		// 保护场上尚未消散的临时呕血/飞溅粒子正在引用的材质及其主贴图，避免热刷瞬间变洋红或白块。
		var activeMats = new HashSet<Material>();
		foreach (var psr in Object.FindObjectsOfType<ParticleSystemRenderer>())
		{
			if (psr != null && psr.sharedMaterial != null)
			{
				activeMats.Add(psr.sharedMaterial);
			}
		}

		var activeTexSet = new HashSet<Texture2D>();
		foreach (var kv in _particleMats)
		{
			if (kv.Value == null)
			{
				continue;
			}

			if (activeMats.Contains(kv.Value))
			{
				kv.Value.hideFlags = HideFlags.None;
				if (kv.Value.mainTexture is Texture2D activeTex && activeTex != null)
				{
					activeTexSet.Add(activeTex);
				}
				continue;
			}
			Object.Destroy(kv.Value);
		}
		_particleMats.Clear();

		foreach (var kv in _texCache)
		{
			if (kv.Value == null)
			{
				continue;
			}

			if (activeTexSet.Contains(kv.Value))
			{
				kv.Value.hideFlags = HideFlags.None;
				continue;
			}
			Object.Destroy(kv.Value);
		}
		_texCache.Clear();
	}

	/// <summary>使单个皮肤的血液配置与贴图缓存失效。</summary>
	internal static void Invalidate(string characterName)
	{
		if (string.IsNullOrEmpty(characterName))
		{
			return;
		}

		_cfgCache.Remove(characterName);
		_noBloodSkins.Remove(characterName);

		var prefix = characterName + "|";
		var removeKeys = new List<string>();
		var deadTexIds = new HashSet<string>(StringComparer.Ordinal);
		foreach (var kv in _texCache)
		{
			if (kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				if (kv.Value != null)
				{
					deadTexIds.Add(kv.Value.GetInstanceID().ToString());
					Object.Destroy(kv.Value);
				}
				removeKeys.Add(kv.Key);
			}
		}
		foreach (var k in removeKeys)
		{
			_texCache.Remove(k);
		}

		if (deadTexIds.Count == 0)
		{
			return;
		}

		var deadMatKeys = new List<string>();
		foreach (var kv in _particleMats)
		{
			var parts = kv.Key.Split('|');
			if (parts.Length >= 2 && deadTexIds.Contains(parts[1]))
			{
				if (kv.Value != null)
				{
					Object.Destroy(kv.Value);
				}

				deadMatKeys.Add(kv.Key);
			}
		}
		foreach (var k in deadMatKeys)
		{
			_particleMats.Remove(k);
		}

		var deadNoseKeys = new List<string>();
		foreach (var kv in _recoloredNose)
		{
			if (!kv.Key.StartsWith("custom|", StringComparison.Ordinal))
			{
				continue;
			}

			var parts = kv.Key.Split('|');
			if (parts.Length >= 3 && deadTexIds.Contains(parts[2]))
			{
				if (kv.Value != null)
				{
					Object.Destroy(kv.Value);
				}

				deadNoseKeys.Add(kv.Key);
			}
		}
		foreach (var k in deadNoseKeys)
		{
			_recoloredNose.Remove(k);
		}
	}

	/// <summary>按皮肤血液配置为运行时生成的粒子系统重设血色与贴图。</summary>
	public static void RecolorParticleByCharacter(ParticleSystem ps, string characterName)
	{
		if (ps == null || string.IsNullOrEmpty(characterName))
		{
			return;
		}

		if (!TryLoadCharacterBlood(characterName, out var cfg, out var customTex))
		{
			return;
		}

		ApplyToParticle(ps, cfg, customTex, persistent: false);
	}

	/// <summary>按皮肤名称读取已缓存的 blood.json 配置。</summary>
	internal static bool TryGetBloodConfig(string characterName, out BloodConfigLoader.Config cfg)
	{
		cfg = null;
		if (!BloodRenderConfig.Enabled || string.IsNullOrEmpty(characterName))
		{
			return false;
		}

		if (_cfgCache.TryGetValue(characterName, out cfg))
		{
			return cfg != null;
		}

		if (_noBloodSkins.Contains(characterName))
		{
			return false;
		}

		cfg = LoadCfgFromMemoryPack(characterName);
		if (cfg != null)
		{
			_cfgCache[characterName] = cfg;
			return true;
		}

		_noBloodSkins.Add(characterName);
		return false;
	}

	/// <summary>读取指定皮肤的 blood.json 配置与已缓存的粒子贴图。</summary>
	internal static bool TryLoadCharacterBlood(string characterName, out BloodConfigLoader.Config cfg, out Texture2D customTex)
	{
		customTex = null;
		if (!TryGetBloodConfig(characterName, out cfg))
		{
			return false;
		}

		customTex = GetCachedBloodTexture(characterName, "Blood/BloodParticle.png");
		return true;
	}

	/// <summary>为新初始化的单个 Limb 应用角色血液配置。</summary>
	internal static void ApplyToLimbByCharacter(Limb limb, string characterName)
	{
		if (limb == null || string.IsNullOrEmpty(characterName))
		{
			return;
		}

		EnsureReflectionChecked();
		if (!TryLoadCharacterBlood(characterName, out var cfg, out var tex))
		{
			return;
		}

		MarkHostModified(limb.transform);
		var limbBloodTex = GetCachedBloodTexture(characterName, "Blood/limbBlood.png");
		ApplyToLimb(limb, cfg, tex, limbBloodTex);
	}

	/// <summary>为单个 FacialExpression 应用角色鼻血贴图或重着色。</summary>
	internal static void ApplyToFaceByCharacter(FacialExpression face, string characterName)
	{
		if (face == null || string.IsNullOrEmpty(characterName))
		{
			return;
		}

		if (!TryGetBloodConfig(characterName, out var cfg))
		{
			if (face.nosebleedSprite != null && _origNoseSprite.ContainsKey(face.nosebleedSprite.GetInstanceID()))
			{
				ApplyNoseBleed(face, null, null);
			}

			return;
		}
		MarkHostModified(face.transform);
		var noseTex = GetCachedBloodTexture(characterName, "Blood/nosebleed.png");
		ApplyNoseBleed(face, cfg, noseTex);
	}

	private static BloodConfigLoader.Config LoadCfgFromMemoryPack(string characterName)
	{
		var pack = SkinAssets.GetInMemory(characterName);
		if (pack == null)
		{
			return null;
		}

		foreach (var kv in pack)
		{
			if (kv.Key.Equals("blood.json", StringComparison.OrdinalIgnoreCase))
			{
				return BloodConfigLoader.Parse(Encoding.UTF8.GetString(kv.Value));
			}
		}
		return null;
	}

	private static Texture2D GetCachedBloodTexture(string characterName, string relPath)
	{
		var norm = relPath.Replace('\\', '/');
		var cacheKey = characterName + "|" + norm;
		if (_texCache.TryGetValue(cacheKey, out var cached))
		{
			if (!ReferenceEquals(cached, null) && cached == null)
			{
				_texCache.Remove(cacheKey);
			}
			else
			{
				return cached;
			}
		}

		Texture2D loaded = null;
		if (loaded == null)
		{
			var pack = SkinAssets.GetInMemory(characterName);
			if (pack != null)
			{
				foreach (var kv in pack)
				{
					if (kv.Key.Equals(norm, StringComparison.OrdinalIgnoreCase))
					{
						loaded = LoadTextureFromBytes(kv.Value, cacheKey);
						break;
					}
				}
			}
		}

		_texCache[cacheKey] = loaded;
		return loaded;
	}

	private static Texture2D LoadTextureFromBytes(byte[] raw, string context = null)
	{
		if (raw == null || raw.Length == 0)
		{
			return null;
		}

		if (!SkinAssets.IsPngDimensionsSafe(raw, context))
		{
			return null;
		}

		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
		{
			filterMode = FilterMode.Point,
			hideFlags = HideFlags.HideAndDontSave,
		};
		try
		{
			if (!ImageConversion.LoadImage(tex, raw, markNonReadable: true))
			{
				Object.Destroy(tex);
				return null;
			}
			return tex;
		}
		catch
		{
			Object.Destroy(tex);
			return null;
		}
	}

}
