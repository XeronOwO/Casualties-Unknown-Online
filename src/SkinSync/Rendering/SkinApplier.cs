// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using UnityEngine;

using static SkinSyncMod.SkinSprites;

using static SkinSyncMod.StockBody;
using static SkinSyncMod.SkinApplierParts;
namespace SkinSyncMod;

/// <summary>加载皮肤贴图与配置并将其应用到角色的肢体、表情、尾巴、翅膀、配件与区块特效。</summary>
public static class SkinApplier
{
	internal const string WingsContainerName = "HwWings";
	internal const string AccessoriesContainerPrefix = "HwAccessories";
	internal const string ZonesContainerPrefix = "HwZones_";

	internal const float PIXELS_PER_UNIT = 8f;
	internal const float UPTORSO_OFFSET_X = 6f;
	internal const float UPTORSO_OFFSET_Y = -10f;
	internal static int SkinStateVersion { get; private set; }

	internal static readonly Dictionary<string, Dictionary<string, Sprite>> _skinCache
		= new Dictionary<string, Dictionary<string, Sprite>>(StringComparer.Ordinal);
	private static readonly Dictionary<string, WingsConfigLoader.Config> _wingsCache
		= new Dictionary<string, WingsConfigLoader.Config>(StringComparer.Ordinal);
	internal static readonly HashSet<string> _skinsWithSidedSprites
		= new HashSet<string>(StringComparer.Ordinal);
	private static readonly Dictionary<GameObject, string> _byChara
		= new Dictionary<GameObject, string>();
	private static readonly Dictionary<GameObject, int> _charTypeByChara
		= new Dictionary<GameObject, int>();
	private static readonly HashSet<GameObject> _vanillaApplied
		= new HashSet<GameObject>();
	private static readonly Dictionary<int, Material> _cleanLitMaterials
		= new Dictionary<int, Material>();

	/// <summary>查询角色对象当前生效的皮肤名称；未应用或处于原版外观时返回 null。</summary>
	public static string GetCharacterByChara(GameObject chara)
	{
		if (chara == null || _vanillaApplied.Contains(chara))
		{
			return null;
		}

		return _byChara.TryGetValue(chara, out var name) ? name : null;
	}

	/// <summary>沿 Body 父级向上查找当前生效的皮肤名，处于原版外观模式或未套用时返回 null。</summary>
	internal static string GetActiveSkinForBody(Body body)
	{
		if (body == null)
		{
			return null;
		}

		var t = body.transform;
		while (t != null)
		{
			var go = t.gameObject;
			if (_byChara.TryGetValue(go, out var name) && !string.IsNullOrEmpty(name))
			{
				if (_vanillaApplied.Contains(go))
				{
					return null;
				}

				return name;
			}
			t = t.parent;
		}
		return null;
	}

	public static Dictionary<string, Sprite> GetSpriteDict(string key)
	{
		if (!string.IsNullOrEmpty(key) && _skinCache.TryGetValue(key, out var d))
		{
			return d;
		}

		return null;
	}
	/// <summary>将指定皮肤完整应用到目标角色对象。</summary>
	public static void ApplySkinToPlayer(GameObject playerObj, string characterName, int remoteCharType = -1)
	{
		if (playerObj == null)
		{
			return;
		}

		var hadPrev = _byChara.TryGetValue(playerObj, out var prevSkin);
		var wasVanilla = _vanillaApplied.Remove(playerObj);

		if (string.IsNullOrEmpty(characterName))
		{
			characterName = prevSkin;
		}

		if (!string.IsNullOrEmpty(characterName))
		{
			_byChara[playerObj] = characterName;
		}

		if (string.IsNullOrEmpty(characterName))
		{
			return;
		}

		var bodyRef = playerObj.GetComponentInChildren<Body>(true);
		var charType = bodyRef != null ? bodyRef.charType : (remoteCharType >= 0 ? remoteCharType : (_charTypeByChara.TryGetValue(playerObj, out var cachedCt) ? cachedCt : 0));
		var sameCharType = _charTypeByChara.TryGetValue(playerObj, out var prevCharType) && prevCharType == charType;
		var sameSkin = !wasVanilla && hadPrev && prevSkin == characterName && sameCharType;
		if (hadPrev && !wasVanilla && prevSkin == characterName && !sameCharType)
		{
			ResetCharacterToVanillaBaseline(playerObj);
		}
		_charTypeByChara[playerObj] = charType;

		if (!_skinCache.TryGetValue(characterName, out var spriteDict) || spriteDict.Count == 0)
		{
			return;
		}

		if (!_wingsCache.TryGetValue(characterName, out var wingsCfg))
		{
			wingsCfg = LoadJsonFromMemoryPack(characterName, "wings.json", WingsConfigLoader.Parse) ?? WingsConfigLoader.Defaults();
			_wingsCache[characterName] = wingsCfg;
		}

		var curIsRight = bodyRef == null || bodyRef.isRight;
		if (!sameSkin)
		{

			foreach (var limb in playerObj.GetComponentsInChildren<Limb>(true))
			{
				ReplaceLimbSprite(limb, spriteDict, curIsRight, charType);
			}

			foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
			{
				ReplaceTailSprite(tail, spriteDict, curIsRight, charType);
			}

			foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
			{
				ReplaceFacialExpressionSprites(face, spriteDict, curIsRight, charType);
			}

			EnsureWingsAttached(playerObj, spriteDict, wingsCfg);

			foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
			{
				TailFlowDeform deform = null;
				foreach (var d in tail.GetComponents<TailFlowDeform>())
				{
					if (d != null && !d.IsDisposed)
					{
						deform = d;
						break;
					}
				}
				if (deform == null && tail.enabled && tail.GetComponent<SpriteRenderer>() != null)
				{
					deform = tail.gameObject.AddComponent<TailFlowDeform>();
				}

				if (deform != null)
				{
					deform.BindOwner(playerObj);
					deform.enabled = true;
				}
			}
		}

		var accEntries = LoadJsonFromMemoryPack(characterName, "accessories.json", AccessoryConfigLoader.Parse) ?? new List<AccessoryConfigLoader.Entry>();
		AccessoryAttacher.Apply(playerObj, accEntries, spriteDict, characterName);
		if (!sameSkin)
		{
			ZonesAttacher.Apply(playerObj, characterName);
		}

		if (BloodRenderConfig.Enabled)
		{
			BloodAttacher.Apply(playerObj, characterName);
		}
		else
		{
			BloodAttacher.Restore(playerObj);
		}

		EnsureLimbDirWatcher(playerObj, bodyRef, curIsRight);
		SkinStateVersion++;
		if (bodyRef != null)
		{
			WoundViewAttacher.RefreshForBody(bodyRef);
		}
	}

	internal static bool ReapplyFaceIfNeeded(FacialExpression face)
	{
		if (face == null)
		{
			return false;
		}

		GameObject host = null;
		string characterName = null;
		var t = face.transform;
		while (t != null)
		{
			if (_byChara.TryGetValue(t.gameObject, out var name) && !string.IsNullOrEmpty(name))
			{
				host = t.gameObject;
				characterName = name;
				break;
			}
			t = t.parent;
		}

		if (host == null)
		{
			return false;
		}

		if (_vanillaApplied.Contains(host))
		{
			return true;
		}

		if (!_skinCache.TryGetValue(characterName, out var spriteDict) || spriteDict == null)
		{
			return true;
		}

		var body = face.body != null ? face.body : host.GetComponentInChildren<Body>(true);
		var isRight = body == null || body.isRight;
		var charType = body != null ? body.charType : 0;

		ReplaceFacialExpressionSprites(face, spriteDict, isRight, charType);

		if (BloodRenderConfig.Enabled)
		{
			BloodAttacher.ApplyToFaceByCharacter(face, characterName);
		}
		return true;
	}
	/// <summary>获取受 2D 光照影响但不受肢体血污参数污染的共享干净材质。</summary>
	internal static Material GetSharedCleanLitMaterial(SpriteRenderer refSr)
	{
		if (WorldGeneration.world != null && WorldGeneration.world.defaultMat != null)
		{
			return WorldGeneration.world.defaultMat;
		}

		if (refSr == null || refSr.sharedMaterial == null || refSr.sharedMaterial.shader == null)
		{
			return null;
		}

		var shaderId = refSr.sharedMaterial.shader.GetInstanceID();
		if (_cleanLitMaterials.TryGetValue(shaderId, out var cached) && cached != null)
		{
			return cached;
		}

		var clean = new Material(refSr.sharedMaterial) { hideFlags = HideFlags.HideAndDontSave };
		TailFlowDeform.ResetTransientLimbUniforms(clean);
		_cleanLitMaterials[shaderId] = clean;
		return clean;
	}

	/// <summary>清除未登记皮肤的远端角色在克隆母版时继承的自定义贴图、配件与模组容器。</summary>
	internal static void EnsureUnassignedRemoteVanilla(GameObject playerObj, int charType)
	{
		if (playerObj == null)
		{
			return;
		}

		_byChara.Remove(playerObj);
		_charTypeByChara.Remove(playerObj);
		_vanillaApplied.Remove(playerObj);
		SanitizeClonedBodyToStock(playerObj, charType);
		SkinStateVersion++;
		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body != null)
		{
			WoundViewAttacher.RefreshForBody(body);
		}
	}

	/// <summary>将已套用皮肤的角色恢复为游戏原版贴图并移除模组挂载物。</summary>
	public static void RestoreVanillaSkin(GameObject playerObj)
	{
		if (playerObj == null)
		{
			return;
		}

		ResetCharacterToVanillaBaseline(playerObj);
		_vanillaApplied.Add(playerObj);
		SkinStateVersion++;
		var body = playerObj.GetComponentInChildren<Body>(true);
		if (body != null)
		{
			WoundViewAttacher.RefreshForBody(body);
		}
	}

	internal static void DestroyModContainers(GameObject playerObj)
	{
		// TailDeformMesh 由所属 TailFlowDeform.OnDestroy 独占释放，避免同帧延迟销毁误删存活组件的子网格。
		var doomed = new List<GameObject>();
		foreach (var tf in playerObj.GetComponentsInChildren<Transform>(true))
		{
			if (tf == null)
			{
				continue;
			}

			var n = tf.name;
			if (n == WingsContainerName
				|| n == AccessoriesContainerPrefix
				|| n.StartsWith(AccessoriesContainerPrefix + "_", StringComparison.Ordinal)
				|| n.StartsWith(ZonesContainerPrefix, StringComparison.Ordinal))
			{
				doomed.Add(tf.gameObject);
			}
		}
		foreach (var go in doomed)
		{
			if (go != null)
			{
				go.SetActive(false);
				Object.Destroy(go);
			}
		}
	}
	/// <summary>角色左右朝向翻转时按需刷新带侧向变体的肢体、尾巴、面部与配件贴图。</summary>
	public static void RefreshSidedSprites(GameObject playerObj, bool isRight)
	{
		if (playerObj == null || _vanillaApplied.Contains(playerObj))
		{
			return;
		}

		if (!_byChara.TryGetValue(playerObj, out var character) || string.IsNullOrEmpty(character))
		{
			return;
		}

		if (!_skinCache.TryGetValue(character, out var spriteDict) || spriteDict == null)
		{
			return;
		}

		if (_skinsWithSidedSprites.Contains(character))
		{
			var body = playerObj.GetComponentInChildren<Body>(true);
			var charType = body != null ? body.charType : 0;

			foreach (var limb in playerObj.GetComponentsInChildren<Limb>(true))
			{
				ReplaceLimbSprite(limb, spriteDict, isRight, charType);
			}

			foreach (var tail in playerObj.GetComponentsInChildren<TailScript>(true))
			{
				ReplaceTailSprite(tail, spriteDict, isRight, charType);
			}

			foreach (var face in playerObj.GetComponentsInChildren<FacialExpression>(true))
			{
				ReplaceFacialExpressionSprites(face, spriteDict, isRight, charType);
			}
		}

		AccessoryAttacher.RefreshSidedSprites(playerObj, spriteDict, isRight);
	}

	private static void EnsureLimbDirWatcher(GameObject playerObj, Body body, bool isRight)
	{
		if (playerObj == null)
		{
			return;
		}

		var watcher = playerObj.GetComponent<LimbDirWatcher>();
		if (watcher == null || !watcher.enabled)
		{
			watcher = playerObj.AddComponent<LimbDirWatcher>();
		}

		watcher.SyncDirection(body, isRight);
	}

	internal static Sprite ResolveSidedSprite(Dictionary<string, Sprite> dict, string baseName, char side, bool isRight)
		=> Resolve.SidedSpriteLookup.Find(dict, baseName, side, isRight);

	internal static void Retire(string key)
	{
		Cancel(key);
		if (_skinCache.TryGetValue(key, out var sprites))
		{
			DestroySpriteDict(sprites);
		}

		_skinCache.Remove(key);
		_wingsCache.Remove(key);
		_skinsWithSidedSprites.Remove(key);

		ZonesConfigLoader.Invalidate(key);
		BloodAttacher.Invalidate(key);
		WoundViewAttacher.Invalidate(key);
		FurPaletteExtractor.Invalidate(key);
	}

	internal static void Forget(GameObject go)
	{
		if (go != null)
		{
			RestoreVanillaSkin(go);
		}

		_byChara.Remove(go);
		_vanillaApplied.Remove(go);
		_charTypeByChara.Remove(go);
		SkinAppearance.Remove(go);
	}
	private static void ResetCharacterToVanillaBaseline(GameObject playerObj)
	{
		RestoreVanillaParts(playerObj);
		BloodAttacher.Restore(playerObj);
		AccessoryAttacher.Apply(playerObj, null, null, null);
		DestroyModContainers(playerObj);
	}

	/// <summary>Keep stock baselines until the last skinned body leaves the scene.</summary>
	internal static void OnSceneChanged()
	{
		PruneDeadObjects();
		// Additive scene unloads can leave existing skinned bodies alive.
		if (_byChara.Count == 0)
		{
			ClearBaselineDictionaries();
			BloodAttacher.OnSceneChanged();
			WoundViewAttacher.OnSceneChanged();
		}
		SkinStateVersion++;
	}

	internal static void PruneDeadObjects()
	{
		var dead = new List<GameObject>();
		foreach (var kv in _byChara)
		{
			if (kv.Key == null)
			{
				dead.Add(kv.Key);
			}
		}
		foreach (var go in dead)
		{
			_byChara.Remove(go);
			_charTypeByChara.Remove(go);
		}
		_vanillaApplied.RemoveWhere(go => go == null);
	}

}
