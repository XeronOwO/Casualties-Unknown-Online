// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SkinSyncMod;

/// <summary>解析并缓存皮肤目录下的 baseSizes.json 原始尺寸配置。</summary>
internal static class BaseSizesLoader
{
	private static readonly char[] PathSeparators = { '/', '\\' };

	/// <summary>从 JSON 文本安全解析 entries 下贴图名到 [w, h] 基准像素尺寸的映射。</summary>
	internal static Dictionary<string, Vector2Int> ParseContent(string json)
	{
		var dict = new Dictionary<string, Vector2Int>();
		if (string.IsNullOrWhiteSpace(json))
		{
			return dict;
		}

		try
		{
			var root = JObject.Parse(json);
			if (!(root["entries"] is JObject entriesObj))
			{
				return dict;
			}

			foreach (var prop in entriesObj.Properties())
			{
				if (!(prop.Value is JArray arr) || arr.Count < 2)
				{
					continue;
				}

				if (!TryReadPositiveInt(arr[0], out var w) || !TryReadPositiveInt(arr[1], out var h))
				{
					continue;
				}

				var key = prop.Name ?? string.Empty;
				var slash = key.LastIndexOfAny(PathSeparators);
				var fileName = slash >= 0 ? key.Substring(slash + 1) : key;
				if (fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
				{
					fileName = fileName.Substring(0, fileName.Length - 4);
				}
				if (!string.IsNullOrEmpty(fileName) && !dict.ContainsKey(fileName))
				{
					dict[fileName] = new Vector2Int(w, h);
				}
			}
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("BaseSizesLoader");
		}
		return dict;
	}

	private static bool TryReadPositiveInt(JToken token, out int value)
	{
		value = 0;
		if (token == null)
		{
			return false;
		}

		if (token.Type == JTokenType.Integer)
		{
			var v = token.Value<long>();
			if (v <= 0 || v > int.MaxValue)
			{
				return false;
			}

			value = (int)v;
			return true;
		}
		if (token.Type == JTokenType.Float)
		{
			var dv = token.Value<double>();
			if (double.IsNaN(dv) || double.IsInfinity(dv) || dv <= 0d || dv > int.MaxValue || dv != Math.Floor(dv))
			{
				return false;
			}
			value = (int)dv;
			return true;
		}
		return false;
	}

}
