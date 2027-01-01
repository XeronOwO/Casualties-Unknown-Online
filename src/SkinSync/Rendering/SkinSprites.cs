// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

using static SkinSyncMod.SkinApplier;

namespace SkinSyncMod;

internal static class SkinSprites
{
	private sealed class Pending
	{
		internal readonly Dictionary<string, Sprite> Sprites = new(StringComparer.OrdinalIgnoreCase);
		internal IEnumerator<bool> Reader;
	}

	private static readonly Dictionary<string, Pending> Jobs = new(StringComparer.Ordinal);

	internal static void Queue(string key)
	{
		if (!Jobs.ContainsKey(key))
		{
			var job = new Pending();
			job.Reader = ReadSprites(key, job.Sprites).GetEnumerator();
			Jobs.Add(key, job);
		}
	}

	internal static void Cancel(string key)
	{
		if (Jobs.Remove(key, out var job))
		{
			job.Reader.Dispose();
			DestroySpriteDict(job.Sprites);
		}
	}

	// Unity texture creation stays on the main thread. Publish the complete set
	// atomically, sharing it between all wearers of this content hash.
	internal static bool Pump()
	{
		foreach (var pair in Jobs)
		{
			var task = pair.Value;
			try
			{
				var started = Time.realtimeSinceStartup;
				for (var count = 0; count < 4; count++)
				{
					if (!task.Reader.MoveNext())
					{
						task.Reader.Dispose();
						Jobs.Remove(pair.Key);
						RecordSidedVariantFlag(pair.Key, task.Sprites);
						_skinCache.Add(pair.Key, task.Sprites);
						return true;
					}
					if (Time.realtimeSinceStartup - started >= 0.002f)
					{
						break;
					}
				}
			}
			catch (Exception)
			{
				Cancel(pair.Key);
				SkinDiagnostics.Warn("sprite preparation");
			}
			break;
		}
		return false;
	}

	private static void RecordSidedVariantFlag(string character, Dictionary<string, Sprite> dict)
	{
		foreach (var name in dict.Keys)
		{
			if (IsSidedSpriteName(name))
			{
				_skinsWithSidedSprites.Add(character);
				return;
			}
		}
	}

	private static bool IsSidedSpriteName(string fileName)
	{
		if (string.IsNullOrEmpty(fileName))
		{
			return false;
		}

		return fileName.StartsWith("R_", StringComparison.OrdinalIgnoreCase)
			|| fileName.EndsWith("F", StringComparison.OrdinalIgnoreCase)
			|| fileName.EndsWith("B", StringComparison.OrdinalIgnoreCase)
			|| fileName.EndsWith("Alt", StringComparison.OrdinalIgnoreCase);
	}

	private static void BuildSpriteInto(Dictionary<string, Sprite> dict, string fileName, byte[] data, Dictionary<string, Vector2Int> baseSizes)
	{
		if (string.IsNullOrEmpty(fileName) || data == null || data.Length == 0 || dict.ContainsKey(fileName))
		{
			return;
		}

		if (!SkinAssets.IsPngDimensionsSafe(data, fileName))
		{
			return;
		}

		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
		{
			filterMode = FilterMode.Point,
			hideFlags = HideFlags.HideAndDontSave,
		};
		var markNonReadable = !fileName.Contains("tail", StringComparison.OrdinalIgnoreCase)
			&& !fileName.Contains("head", StringComparison.OrdinalIgnoreCase)
			&& !fileName.Contains("torso", StringComparison.OrdinalIgnoreCase);
		try
		{
			if (!ImageConversion.LoadImage(tex, data, markNonReadable))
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

		var ppu = PIXELS_PER_UNIT;
		if (baseSizes != null && baseSizes.TryGetValue(fileName, out var baseSize) && baseSize.x > 0)
		{
			ppu = PIXELS_PER_UNIT * (tex.width / (float)baseSize.x);
		}

		var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
		sprite.name = fileName;
		sprite.hideFlags = HideFlags.HideAndDontSave;
		dict[fileName] = sprite;
	}

	internal static T LoadJsonFromMemoryPack<T>(string character, string fileName, Func<string, T> parser) where T : class
	{
		var pack = SkinAssets.GetInMemory(character);
		if (pack == null)
		{
			return null;
		}

		foreach (var kv in pack)
		{
			if (kv.Key.Equals(fileName, StringComparison.OrdinalIgnoreCase))
			{
				return parser(Encoding.UTF8.GetString(kv.Value));
			}
		}
		return null;
	}

	private static IEnumerable<bool> ReadSprites(string character, Dictionary<string, Sprite> dict)
	{
		var pack = SkinAssets.GetInMemory(character);
		if (pack == null)
		{
			yield break;
		}

		Dictionary<string, Vector2Int> baseSizes = null;
		foreach (var kv in pack)
		{
			if (kv.Key.EndsWith("baseSizes.json", StringComparison.OrdinalIgnoreCase))
			{
				baseSizes = BaseSizesLoader.ParseContent(Encoding.UTF8.GetString(kv.Value));
			}
		}
		var orderedEntries = new List<KeyValuePair<string, byte[]>>(pack.Count);
		foreach (var kv in pack)
		{
			if (!kv.Key.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			if (kv.Key.EndsWith(".zones.png", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			if (SkinPathResolver.IsExcludedSkinRelPath(kv.Key))
			{
				continue;
			}

			if (WoundSprites.IsWoundViewRelPath(kv.Key))
			{
				continue;
			}

			if (SkinPathResolver.IsMenuRelPath(kv.Key))
			{
				continue;
			}

			orderedEntries.Add(kv);
		}
		// 与磁盘加载保持一致的目录优先级，防止内存包中非常规子目录的同名 PNG 遮蔽标准目录贴图。
		orderedEntries.Sort((a, b) => SkinPathResolver.CompareSkinRelPathPriority(a.Key, b.Key));
		for (var i = 0; i < orderedEntries.Count; i++)
		{
			var kv = orderedEntries[i];
			BuildSpriteInto(dict, Path.GetFileNameWithoutExtension(kv.Key), kv.Value, baseSizes);
			yield return true;
		}

	}

	internal static void DestroySpriteDict(Dictionary<string, Sprite> dict)
	{
		if (dict == null)
		{
			return;
		}

		foreach (var kv in dict)
		{
			if (kv.Value == null)
			{
				continue;
			}

			if (kv.Value.texture != null)
			{
				Object.Destroy(kv.Value.texture);
			}

			Object.Destroy(kv.Value);
		}
	}
}
