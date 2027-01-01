// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using static SkinSyncMod.WoundSprites;

namespace SkinSyncMod;

/// <summary>按被观察角色当前生效皮肤替换 WoundView 伤势面板贴图，维护原版尺寸比例与彩色肌肉层显示。</summary>
internal static class WoundViewAttacher
{
	internal const float PIXELS_PER_UNIT = 8f;

	internal sealed class WoundSkinData
	{
		public readonly Dictionary<string, Sprite> Sprites
			= new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
		public readonly Dictionary<string, Sprite>[] SpeciesSprites =
		{
			new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase),
			new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase),
			new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase),
		};
		public readonly List<Sprite> OwnedSprites = new List<Sprite>();
		public readonly HashSet<Sprite> ColoredSprites = new HashSet<Sprite>();
		public Dictionary<string, Vector2Int> BaseSizes;
	}

	private struct ViewAppliedKey : IEquatable<ViewAppliedKey>
	{
		public int BodyId;
		public int CharType;
		public int SkinVersion;
		public string SkinName;

		public bool Equals(ViewAppliedKey other)
			=> BodyId == other.BodyId
			&& CharType == other.CharType
			&& SkinVersion == other.SkinVersion
			&& string.Equals(SkinName, other.SkinName, StringComparison.Ordinal);
	}

	internal static readonly string[] HeadOuterNames = { "headoutline", "milkheadouter", "headOuterDune" };
	internal static readonly string[] HeadInnerNames = { "headMiddle", "milkheadmiddle", "headMiddleDune" };

	internal static readonly HashSet<string> KnownWoundSpriteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"abdomenMiddle", "abdomenOutline",
		"armMiddle", "armOutline",
		"crusMiddle", "crusOutline",
		"disfiguredExpWound", "eyeGoneExpWound",
		"footMiddle", "footOutline",
		"forearmMiddle", "forearmOutline",
		"handMiddle", "handOutline",
		"headMiddle", "headMiddleDune", "headOuterDune", "headoutline",
		"milkheadmiddle", "milkheadouter",
		"thighMiddle", "thighOutline",
		"thoraxMiddle", "thoraxOutline",
	};

	internal static readonly Dictionary<string, WoundSkinData> _skinCache
		= new Dictionary<string, WoundSkinData>(StringComparer.Ordinal);
	internal static readonly HashSet<string> _emptySkins
		= new HashSet<string>(StringComparer.Ordinal);
	internal static readonly HashSet<Sprite> _customSprites
		= new HashSet<Sprite>();

	private const int ImagePruneThreshold = 256;

	private static readonly HashSet<WoundView> _activeViews = new HashSet<WoundView>();
	private static readonly List<WoundView> _viewSnapshot = new List<WoundView>(8);
	private static readonly List<WoundView> _deadViews = new List<WoundView>(4);
	private static readonly Dictionary<int, Image[]> _muscleImagesByView = new Dictionary<int, Image[]>();

	private static readonly Dictionary<int, Image> _trackedImages = new Dictionary<int, Image>();
	private static readonly List<int> _deadImageIds = new List<int>();
	private static readonly Dictionary<int, Sprite> _origImageSprites = new Dictionary<int, Sprite>();
	private static readonly Dictionary<int, Vector2> _stockImageSizes = new Dictionary<int, Vector2>();
	private static readonly Dictionary<int, Sprite> _origSrSprites = new Dictionary<int, Sprite>();
	private static readonly Dictionary<int, ViewAppliedKey> _lastAppliedByView = new Dictionary<int, ViewAppliedKey>();

	internal static void OnSceneChanged()
	{
		_activeViews.Clear();
		_viewSnapshot.Clear();
		_deadViews.Clear();
		_muscleImagesByView.Clear();
		_trackedImages.Clear();
		_deadImageIds.Clear();
		_origImageSprites.Clear();
		_stockImageSizes.Clear();
		_origSrSprites.Clear();
		_lastAppliedByView.Clear();
	}

	private static void RegisterActiveView(WoundView view)
	{
		if (view != null && view.gameObject.scene.IsValid())
		{
			_activeViews.Add(view);
		}
	}

	private static List<WoundView> CollectActiveViews()
	{
		_viewSnapshot.Clear();
		if (_activeViews.Count > 0)
		{
			_deadViews.Clear();
			foreach (var v in _activeViews)
			{
				if (v == null || !v.gameObject.scene.IsValid())
				{
					_deadViews.Add(v);
					continue;
				}
				_viewSnapshot.Add(v);
			}
			for (var i = 0; i < _deadViews.Count; i++)
			{
				var dead = _deadViews[i];
				_activeViews.Remove(dead);
				if (!ReferenceEquals(dead, null))
				{
					var deadId = dead.GetInstanceID();
					_muscleImagesByView.Remove(deadId);
					_lastAppliedByView.Remove(deadId);
				}
			}
			_deadViews.Clear();
		}

		if (_viewSnapshot.Count == 0)
		{
			foreach (var v in Resources.FindObjectsOfTypeAll<WoundView>())
			{
				if (v == null || !v.gameObject.scene.IsValid())
				{
					continue;
				}

				_activeViews.Add(v);
				_viewSnapshot.Add(v);
			}
		}
		return _viewSnapshot;
	}

	private static Image[] GetMuscleImages(WoundView view)
	{
		if (view == null || view.limbImages == null)
		{
			return null;
		}

		var viewId = view.GetInstanceID();
		var count = view.limbImages.Length;
		if (_muscleImagesByView.TryGetValue(viewId, out var cached) && cached != null && cached.Length == count)
		{
			return cached;
		}

		var arr = new Image[count];
		for (var i = 0; i < count; i++)
		{
			var outer = view.limbImages[i];
			if (outer != null && outer.transform.childCount > 0)
			{
				arr[i] = outer.transform.GetChild(0).GetComponent<Image>();
			}
		}
		_muscleImagesByView[viewId] = arr;
		return arr;
	}

	/// <summary>伤势面板切换目标或重置物种头图后强制重涂自定义贴图并维持彩色肌肉层显示。</summary>
	internal static void OnTargetApplied(WoundView view, Body body)
	{
		if (view == null)
		{
			return;
		}

		RegisterActiveView(view);
		_lastAppliedByView.Remove(view.GetInstanceID());
		Apply(view, body != null ? body : view.body);
		ApplyCustomMuscleColors(view);
	}

	/// <summary>刷新场景中所有打开或已实例化的伤势面板。</summary>
	internal static void RefreshAll()
	{
		_lastAppliedByView.Clear();
		var views = CollectActiveViews();
		for (var i = 0; i < views.Count; i++)
		{
			var view = views[i];
			if (view != null)
			{
				Apply(view, view.body);
			}
		}
	}

	/// <summary>当指定躯体的皮肤或原版开关变化时同步刷新正在观察它的伤势面板。</summary>
	internal static void RefreshForBody(Body body)
	{
		if (body == null)
		{
			return;
		}

		var views = CollectActiveViews();
		for (var i = 0; i < views.Count; i++)
		{
			var view = views[i];
			if (view == null || view.body != body)
			{
				continue;
			}

			_lastAppliedByView.Remove(view.GetInstanceID());
			Apply(view, body);
		}
	}

	/// <summary>清理单个皮肤的伤势面板贴图缓存并安全释放纹理。</summary>
	internal static void Invalidate(string skinID)
	{
		if (string.IsNullOrEmpty(skinID))
		{
			return;
		}

		_emptySkins.Remove(skinID);
		if (!_skinCache.TryGetValue(skinID, out var retired))
		{
			return;
		}

		RestoreViewsUsing(retired);
		_skinCache.Remove(skinID);
		DestroyData(retired);
		_lastAppliedByView.Clear();
	}

	/// <summary>清空全部伤势面板贴图缓存并先将面板还原至原版基线。</summary>
	internal static void ClearCaches()
	{
		var views = CollectActiveViews();
		for (var i = 0; i < views.Count; i++)
		{
			var view = views[i];
			if (view != null)
			{
				ApplyWithData(view, view.body, null);
			}
		}

		foreach (var kv in _skinCache)
		{
			DestroyData(kv.Value);
		}
		_skinCache.Clear();
		_emptySkins.Clear();
		_customSprites.Clear();
		_lastAppliedByView.Clear();
	}

	/// <summary>对指定 WoundView 实例应用或还原自定义伤势贴图。</summary>
	internal static void Apply(WoundView view, Body bodyOverride = null)
	{
		if (view == null)
		{
			return;
		}

		RegisterActiveView(view);
		var body = bodyOverride != null ? bodyOverride : view.body;
		var skinVersion = SkinApplier.SkinStateVersion;
		var skinName = SkinApplier.GetActiveSkinForBody(body);
		var data = string.IsNullOrEmpty(skinName) ? null : GetOrLoad(skinName);
		ApplyWithData(view, body, data);

		_lastAppliedByView[view.GetInstanceID()] = new ViewAppliedKey
		{
			BodyId = body != null ? body.GetInstanceID() : 0,
			CharType = body != null ? body.charType : 0,
			SkinVersion = skinVersion,
			SkinName = skinName ?? string.Empty,
		};
	}

	/// <summary>在 WoundView.UpdateView 后检查目标与全局皮肤版本变化，维持彩色肌肉层不被原版底色染黑。</summary>
	internal static void OnUpdateView(WoundView view)
	{
		if (view == null)
		{
			return;
		}

		RegisterActiveView(view);
		var body = view.body;
		var bodyId = body != null ? body.GetInstanceID() : 0;
		var charType = body != null ? body.charType : 0;
		var skinVersion = SkinApplier.SkinStateVersion;
		var viewId = view.GetInstanceID();

		if (_lastAppliedByView.TryGetValue(viewId, out var prevKey)
			&& prevKey.BodyId == bodyId
			&& prevKey.CharType == charType
			&& prevKey.SkinVersion == skinVersion)
		{
			ApplyCustomMuscleColors(view);
			return;
		}

		var skinName = SkinApplier.GetActiveSkinForBody(body);
		if (!_lastAppliedByView.TryGetValue(viewId, out prevKey)
			|| prevKey.BodyId != bodyId
			|| prevKey.CharType != charType
			|| !string.Equals(prevKey.SkinName, skinName ?? string.Empty, StringComparison.Ordinal))
		{
			Apply(view, body);
		}
		else
		{
			prevKey.SkinVersion = skinVersion;
			_lastAppliedByView[viewId] = prevKey;
		}

		ApplyCustomMuscleColors(view);
	}

	private static void ApplyCustomMuscleColors(WoundView view)
	{
		if (view == null || view.armorMode || view.limbImages == null)
		{
			return;
		}

		var skinName = _lastAppliedByView.TryGetValue(view.GetInstanceID(), out var applied)
			? applied.SkinName
			: SkinApplier.GetActiveSkinForBody(view.body);
		if (string.IsNullOrEmpty(skinName))
		{
			return;
		}

		var data = GetOrLoad(skinName);
		if (data == null || data.ColoredSprites.Count == 0)
		{
			return;
		}

		var muscles = GetMuscleImages(view);
		if (muscles == null)
		{
			return;
		}

		for (var i = 0; i < muscles.Length; i++)
		{
			var middle = muscles[i];
			if (middle == null)
			{
				var outer = view.limbImages[i];
				if (outer != null && outer.transform.childCount > 0)
				{
					middle = outer.transform.GetChild(0).GetComponent<Image>();
					muscles[i] = middle;
				}
				if (middle == null)
				{
					continue;
				}
			}
			if (middle.sprite == null || !data.ColoredSprites.Contains(middle.sprite))
			{
				continue;
			}

			var c = middle.color;
			middle.color = new Color(1f, 1f, 1f, c.a);
		}
	}

	/// <summary>替换动态挂载到肢体框上的伤口贴片并按原图比例缩放。</summary>
	internal static void ApplyDynamicLimbImage(WoundView view, Image added, Body limbBody = null)
	{
		if (view == null || added == null || added.sprite == null)
		{
			return;
		}

		RegisterActiveView(view);
		PruneDeadImagesIfNeeded();
		var body = limbBody != null ? limbBody : view.body;
		var skinName = SkinApplier.GetActiveSkinForBody(body);
		if (string.IsNullOrEmpty(skinName))
		{
			return;
		}

		var data = GetOrLoad(skinName);
		if (data == null)
		{
			return;
		}

		var charType = body != null ? Mathf.Clamp(body.charType, 0, 2) : 0;
		var stock = added.sprite;
		var id = added.GetInstanceID();
		var stockSize = added.rectTransform.sizeDelta;
		_trackedImages[id] = added;
		_origImageSprites[id] = stock;
		_stockImageSizes[id] = stockSize;

		if (TryResolveSprite(data, charType, stock.name, out var custom))
		{
			added.sprite = custom;
			FitToStock(added, stockSize, stock, custom, data.BaseSizes);
		}
	}

	private static void ApplyWithData(WoundView view, Body body, WoundSkinData data)
	{
		if (view == null)
		{
			return;
		}

		PruneDeadImagesIfNeeded();
		var charType = body != null ? Mathf.Clamp(body.charType, 0, 2) : 0;

		var headOuter = view.limbImages != null && view.limbImages.Length > 0 ? view.limbImages[0] : null;
		var headInner = headOuter != null && headOuter.transform.childCount > 0
			? headOuter.transform.GetChild(0).GetComponent<Image>()
			: null;

		foreach (var img in view.GetComponentsInChildren<Image>(true))
		{
			if (img == null || img.sprite == null)
			{
				continue;
			}

			var id = img.GetInstanceID();

			Sprite stockSprite;
			Vector2 stockSize;
			if (img == headOuter && TryGetStockHeadSprite(view, charType, false, out stockSprite))
			{
				stockSize = ComputeNativeUiSize(img, stockSprite);
				_trackedImages[id] = img;
				_origImageSprites[id] = stockSprite;
				_stockImageSizes[id] = stockSize;
			}
			else if (img == headInner && TryGetStockHeadSprite(view, charType, true, out stockSprite))
			{
				stockSize = ComputeNativeUiSize(img, stockSprite);
				_trackedImages[id] = img;
				_origImageSprites[id] = stockSprite;
				_stockImageSizes[id] = stockSize;
			}
			else
			{
				if (!_customSprites.Contains(img.sprite))
				{
					_trackedImages[id] = img;
					_origImageSprites[id] = img.sprite;
					_stockImageSizes[id] = img.rectTransform.sizeDelta;
				}
				if (!_origImageSprites.TryGetValue(id, out stockSprite) || stockSprite == null)
				{
					continue;
				}

				if (!_stockImageSizes.TryGetValue(id, out stockSize))
				{
					stockSize = img.rectTransform.sizeDelta;
				}
			}

			if (data != null && TryResolveSprite(data, charType, stockSprite.name, out var custom))
			{
				if (img.sprite != custom)
				{
					img.sprite = custom;
				}
				FitToStock(img, stockSize, stockSprite, custom, data.BaseSizes);
			}
			else if (_customSprites.Contains(img.sprite))
			{
				img.sprite = stockSprite;
				img.rectTransform.sizeDelta = stockSize;
			}
		}

		foreach (var sr in view.GetComponentsInChildren<SpriteRenderer>(true))
		{
			if (sr == null || sr.sprite == null)
			{
				continue;
			}

			var id = sr.GetInstanceID();
			if (!_customSprites.Contains(sr.sprite))
			{
				_origSrSprites[id] = sr.sprite;
			}
			if (!_origSrSprites.TryGetValue(id, out var stockSr) || stockSr == null)
			{
				continue;
			}

			if (data != null && TryResolveSprite(data, charType, stockSr.name, out var customSr))
			{
				sr.sprite = customSr;
			}
			else if (_customSprites.Contains(sr.sprite))
			{
				sr.sprite = stockSr;
			}
		}
	}

	private static void PruneDeadImagesIfNeeded()
	{
		if (_trackedImages.Count <= ImagePruneThreshold)
		{
			return;
		}

		_deadImageIds.Clear();
		foreach (var kv in _trackedImages)
		{
			if (kv.Value == null)
			{
				_deadImageIds.Add(kv.Key);
			}
		}
		for (var i = 0; i < _deadImageIds.Count; i++)
		{
			var deadId = _deadImageIds[i];
			_trackedImages.Remove(deadId);
			_origImageSprites.Remove(deadId);
			_stockImageSizes.Remove(deadId);
		}
		_deadImageIds.Clear();
	}

	private static void RestoreViewsUsing(WoundSkinData retired)
	{
		if (retired == null || retired.OwnedSprites.Count == 0)
		{
			return;
		}

		var set = new HashSet<Sprite>(retired.OwnedSprites);
		var views = CollectActiveViews();
		for (var i = 0; i < views.Count; i++)
		{
			var view = views[i];
			if (view == null)
			{
				continue;
			}

			var touched = false;
			foreach (var img in view.GetComponentsInChildren<Image>(true))
			{
				if (img != null && img.sprite != null && set.Contains(img.sprite)) { touched = true; break; }
			}
			if (!touched)
			{
				foreach (var sr in view.GetComponentsInChildren<SpriteRenderer>(true))
				{
					if (sr != null && sr.sprite != null && set.Contains(sr.sprite)) { touched = true; break; }
				}
			}
			if (touched)
			{
				ApplyWithData(view, view.body, null);
			}
		}
	}

}
