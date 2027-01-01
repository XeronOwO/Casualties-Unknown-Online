// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

using static SkinSyncMod.WoundViewAttacher;

namespace SkinSyncMod;

internal static class WoundSprites
{
	internal static bool TryGetStockHeadSprite(WoundView view, int charType, bool inner, out Sprite sprite)
	{
		sprite = null;
		if (view.headCharSprites == null || view.headCharSprites.Length < 6)
		{
			return false;
		}

		var idx = Mathf.Clamp(charType, 0, 2) * 2 + (inner ? 1 : 0);
		sprite = view.headCharSprites[idx];
		return sprite != null;
	}

	internal static bool TryResolveSprite(WoundSkinData data, int charType, string stockName, out Sprite sprite)
	{
		sprite = null;
		if (data == null || string.IsNullOrEmpty(stockName))
		{
			return false;
		}

		var speciesDict = data.SpeciesSprites[Mathf.Clamp(charType, 0, 2)];
		if (speciesDict.TryGetValue(stockName, out sprite) && sprite != null)
		{
			return true;
		}

		if (data.Sprites.TryGetValue(stockName, out sprite) && sprite != null)
		{
			return true;
		}

		if (MatchesAny(stockName, HeadOuterNames))
		{
			return TryLookupFallback(speciesDict, HeadOuterNames, stockName, out sprite)
				|| TryLookupFallback(data.Sprites, HeadOuterNames, stockName, out sprite);
		}
		if (MatchesAny(stockName, HeadInnerNames))
		{
			return TryLookupFallback(speciesDict, HeadInnerNames, stockName, out sprite)
				|| TryLookupFallback(data.Sprites, HeadInnerNames, stockName, out sprite);
		}
		return false;
	}

	private static bool MatchesAny(string name, string[] candidates)
	{
		for (var i = 0; i < candidates.Length; i++)
		{
			if (string.Equals(name, candidates[i], StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static bool TryLookupFallback(Dictionary<string, Sprite> dict, string[] candidates, string skip, out Sprite sprite)
	{
		for (var i = 0; i < candidates.Length; i++)
		{
			if (string.Equals(candidates[i], skip, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			if (dict.TryGetValue(candidates[i], out sprite) && sprite != null)
			{
				return true;
			}
		}
		sprite = null;
		return false;
	}

	internal static WoundSkinData GetOrLoad(string skinID)
	{
		if (string.IsNullOrEmpty(skinID) || _emptySkins.Contains(skinID))
		{
			return null;
		}

		if (_skinCache.TryGetValue(skinID, out var cached))
		{
			return cached;
		}

		var data = new WoundSkinData();
		LoadFromMemoryPack(skinID, data);

		if (data.OwnedSprites.Count == 0)
		{
			_emptySkins.Add(skinID);
			return null;
		}

		_skinCache[skinID] = data;
		return data;
	}

	private static bool IsPngSpriteCandidate(string path)
		=> !string.IsNullOrEmpty(path)
		&& path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
		&& !path.EndsWith(".zones.png", StringComparison.OrdinalIgnoreCase);

	private static void LoadFromMemoryPack(string skinID, WoundSkinData data)
	{
		var pack = SkinAssets.GetInMemory(skinID);
		if (pack == null)
		{
			return;
		}

		foreach (var kv in pack)
		{
			if (SkinPathResolver.IsExcludedSkinRelPath(kv.Key))
			{
				continue;
			}

			if (kv.Key.EndsWith("baseSizes.json", StringComparison.OrdinalIgnoreCase))
			{
				data.BaseSizes = BaseSizesLoader.ParseContent(Encoding.UTF8.GetString(kv.Value));
			}
		}

		foreach (var kv in pack)
		{
			if (SkinPathResolver.IsExcludedSkinRelPath(kv.Key) || !IsPngSpriteCandidate(kv.Key) || !IsWoundViewRelPath(kv.Key))
			{
				continue;
			}

			TryBuildSprite(kv.Key, kv.Value, data);
		}

		foreach (var kv in pack)
		{
			if (SkinPathResolver.IsExcludedSkinRelPath(kv.Key) || !IsPngSpriteCandidate(kv.Key) || IsWoundViewRelPath(kv.Key) || IsMenuRelPath(kv.Key))
			{
				continue;
			}

			var name = Path.GetFileNameWithoutExtension(kv.Key);
			if (!KnownWoundSpriteNames.Contains(name))
			{
				continue;
			}

			TryBuildSprite(kv.Key, kv.Value, data);
		}
	}

	private static bool IsMenuRelPath(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return false;
		}

		var norm = relPath.Replace('\\', '/');
		return norm.StartsWith("Menu/", StringComparison.OrdinalIgnoreCase)
			|| norm.IndexOf("/Menu/", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	internal static bool IsWoundViewRelPath(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return false;
		}

		var norm = relPath.Replace('\\', '/');
		return norm.StartsWith("WoundView/", StringComparison.OrdinalIgnoreCase)
			|| norm.IndexOf("/WoundView/", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static int DetectSpeciesSubdir(string relPath)
	{
		if (string.IsNullOrEmpty(relPath))
		{
			return -1;
		}

		var segs = relPath.Replace('\\', '/').Split('/');
		for (var i = 0; i < segs.Length - 1; i++)
		{
			var s = segs[i];
			if (s.Equals("Experiment", StringComparison.OrdinalIgnoreCase) || s.Equals("Exp", StringComparison.OrdinalIgnoreCase))
			{
				return 0;
			}

			if (s.Equals("Milky", StringComparison.OrdinalIgnoreCase))
			{
				return 1;
			}

			if (s.Equals("Dune", StringComparison.OrdinalIgnoreCase))
			{
				return 2;
			}
		}
		return -1;
	}

	private static void TryBuildSprite(string relPath, byte[] rawBytes, WoundSkinData data)
	{
		var spriteName = Path.GetFileNameWithoutExtension(relPath);
		if (string.IsNullOrEmpty(spriteName))
		{
			return;
		}

		var species = DetectSpeciesSubdir(relPath);
		var targetDict = species >= 0 ? data.SpeciesSprites[species] : data.Sprites;
		if (targetDict.ContainsKey(spriteName))
		{
			return;
		}

		var bytes = rawBytes;
		if (bytes == null || bytes.Length == 0)
		{
			return;
		}

		if (!SkinAssets.IsPngDimensionsSafe(bytes, spriteName))
		{
			return;
		}

		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
		{
			filterMode = FilterMode.Point,
			hideFlags = HideFlags.HideAndDontSave,
		};
		try
		{
			if (!ImageConversion.LoadImage(tex, bytes))
			{
				Object.Destroy(tex);
				return;
			}
		}
		catch
		{
			Object.Destroy(tex);
			return;
		}

		var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), PIXELS_PER_UNIT);
		sprite.name = spriteName;
		sprite.hideFlags = HideFlags.HideAndDontSave;

		targetDict[spriteName] = sprite;
		data.OwnedSprites.Add(sprite);
		_customSprites.Add(sprite);
		if (HasColorPixels(tex))
		{
			data.ColoredSprites.Add(sprite);
		}
		// 必须在完成彩色像素扫描后再释放 CPU 可读副本，否则 GetPixels32 会因不可读失败。
		tex.Apply(false, makeNoLongerReadable: true);
	}

	private static bool HasColorPixels(Texture2D tex)
	{
		var pixels = tex.GetPixels32();
		for (var i = 0; i < pixels.Length; i++)
		{
			var p = pixels[i];
			if (p.a < 128)
			{
				continue;
			}

			if (p.r != p.g || p.g != p.b)
			{
				return true;
			}
		}
		return false;
	}

	internal static void DestroyData(WoundSkinData data)
	{
		if (data == null)
		{
			return;
		}

		for (var i = 0; i < data.OwnedSprites.Count; i++)
		{
			var sp = data.OwnedSprites[i];
			if (sp == null)
			{
				continue;
			}

			_customSprites.Remove(sp);
			if (sp.texture != null)
			{
				Object.Destroy(sp.texture);
			}

			Object.Destroy(sp);
		}
	}
	internal static Vector2 ComputeNativeUiSize(Image img, Sprite sp)
	{
		if (sp == null)
		{
			return Vector2.zero;
		}

		var ppu = sp.pixelsPerUnit > 0f ? sp.pixelsPerUnit : 100f;
		var refPpu = img != null && img.canvas != null && img.canvas.referencePixelsPerUnit > 0f
			? img.canvas.referencePixelsPerUnit
			: 100f;
		return sp.rect.size * (refPpu / ppu);
	}

	internal static void FitToStock(
		Image image,
		Vector2 stockBox,
		Sprite stock,
		Sprite custom,
		Dictionary<string, Vector2Int> baseSizes)
	{
		var logicalW = custom.rect.width;
		var logicalH = custom.rect.height;
		if (baseSizes != null && baseSizes.TryGetValue(custom.name, out var bs) && bs.x > 0 && bs.y > 0)
		{
			logicalW = bs.x;
			logicalH = bs.y;
		}

		var stockW = stock != null ? stock.rect.width : 0f;
		var stockH = stock != null ? stock.rect.height : 0f;
		var scaleX = stockW > 0.5f ? logicalW / stockW : 1f;
		var scaleY = stockH > 0.5f ? logicalH / stockH : 1f;
		image.rectTransform.sizeDelta = new Vector2(stockBox.x * scaleX, stockBox.y * scaleY);
	}

}
