// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

using static SkinSyncMod.SkinPreviewCanvas;

namespace SkinSyncMod;

/// <summary>将皮肤目录中的各部位贴图、翅膀、配件与区块特效合成为静态角色预览图。</summary>
public static class SkinPreviewRenderer
{
	internal static Dictionary<string, byte[]> PreviewFiles => SkinAssets.GetInMemory(PreviewKey);
	internal const string PreviewKey = "preview";
	private static readonly Dictionary<string, Pixels> PreviewPixels = new(StringComparer.OrdinalIgnoreCase);

	internal static void ClearPreview() => PreviewPixels.Clear();

	internal static byte[] Preview(Dictionary<string, byte[]> assets, SkinSyncSettings options)
	{
		SkinAssets.Install(PreviewKey, assets);
		try
		{
			ResolvePartNameCache.Clear();
			var rgba = RenderRgba(PreviewKey, PreviewKey, options);
			if (rgba == null)
			{
				return null;
			}

			for (var i = 0; i < rgba.Length / 2; i += 4)
			{
				var other = (CompositeH - i / (4 * CompositeW) - 1) * 4 * CompositeW + i % (4 * CompositeW);
				for (var c = 0; c < 4; c++)
				{
					(rgba[i + c], rgba[other + c]) = (rgba[other + c], rgba[i + c]);
				}
			}
			return rgba;
		}
		finally
		{
			ClearPreview();
			SkinAssets.Remove(PreviewKey);
			ResolvePartNameCache.Clear();
		}
	}

	private static byte[] RenderRgba(string skinId, string skinDir, SkinSyncSettings settings)
	{
		if (string.IsNullOrEmpty(skinDir) || !(SkinAssets.GetInMemory(skinDir) != null))
		{
			return null;
		}

		var canvas = new byte[CompositeW * CompositeH * 4];

		var wings = LoadWings(skinDir);
		var entries = new List<Entry>(DefaultAssembly);
		var accList = SkinSprites.LoadJsonFromMemoryPack(skinDir, "accessories.json", AccessoryConfigLoader.Parse) ?? new List<AccessoryConfigLoader.Entry>();
		var accById = new Dictionary<string, AccessoryConfigLoader.Entry>(StringComparer.Ordinal);
		var accVirtuals = new List<AccVirtual>();

		foreach (var a in accList)
		{
			if (a == null || string.IsNullOrEmpty(a.Id))
			{
				continue;
			}

			var ov = settings != null ? settings.GetAccessoryOverride(skinId, a.Id) : null;
			var effEnabled = ov?.Enabled ?? a.Enabled;
			if (!effEnabled)
			{
				continue;
			}

			accById[a.Id] = a;

			if (!AccessoryParentByLimb.TryGetValue(a.Limb ?? "", out var parentIdx))
			{
				continue;
			}

			var parent = DefaultAssembly[parentIdx];
			var accZ = ov?.ZOrder ?? a.ZOrder;
			var accRot = ov?.Rotation ?? a.Rotation;

			accVirtuals.Add(new AccVirtual
			{
				Tag = "__acc:" + a.Id,
				X = parent.X,
				Y = parent.Y,
				Rotation = parent.Rotation + accRot,
				ZOrder = parent.ZOrder + accZ,
				FlipX = parent.FlipX,
			});

			if (a.SecondaryLimbs != null)
			{
				for (var i = 0; i < a.SecondaryLimbs.Count; i++)
				{
					var sec = a.SecondaryLimbs[i];
					if (sec == null)
					{
						continue;
					}

					if (!AccessoryParentByLimb.TryGetValue(sec.Limb ?? "", out var secIdx))
					{
						continue;
					}

					var secParent = DefaultAssembly[secIdx];
					accVirtuals.Add(new AccVirtual
					{
						Tag = "__acc:" + a.Id + "#" + i.ToString(CultureInfo.InvariantCulture),
						X = secParent.X,
						Y = secParent.Y,
						Rotation = secParent.Rotation + sec.Rotation,
						ZOrder = secParent.ZOrder + sec.ZOrder,
						FlipX = secParent.FlipX,
					});
				}
			}
		}

		foreach (var v in accVirtuals)
		{
			entries.Add(new Entry
			{
				PartName = v.Tag,
				Cat = Category.Accessories,
				X = v.X,
				Y = v.Y,
				Rotation = v.Rotation,
				ZOrder = v.ZOrder,
				FlipX = v.FlipX,
			});
		}

		for (var i = 0; i < entries.Count; i++)
		{
			var e = entries[i];
			if (e.Cat != Category.Wings)
			{
				continue;
			}

			if (!wings.TryGetValue(e.PartName, out var wp))
			{
				continue;
			}

			e.X = wp.X;
			e.Y = wp.Y;
			e.Rotation = wp.Rotation;
			e.ZOrder = wp.ZOrder;
			entries[i] = e;
		}

		(int rootX, int rootY, float rootRot, float halfH)? upL = null;
		(int rootX, int rootY, float rootRot, float halfH)? upR = null;
		var pixelCache = PreviewPixels;
		foreach (var e in entries)
		{
			if (e.Cat != Category.Wings)
			{
				continue;
			}

			if (e.PartName != "wingUL" && e.PartName != "wingUR")
			{
				continue;
			}

			var px = LoadPngCached(Path.Combine(skinDir, "Wings", e.PartName + ".png"), pixelCache);
			if (px.W == 0)
			{
				continue;
			}

			var pose = (e.X, e.Y, e.Rotation, px.H * 0.5f);
			if (e.PartName == "wingUL")
			{
				upL = pose;
			}
			else
			{
				upR = pose;
			}
		}

		entries.Sort((a, b) => a.ZOrder.CompareTo(b.ZOrder));

		foreach (var entry in entries)
		{
			if (entry.Cat == Category.Accessories)
			{
				DrawAccessory(canvas, entry, accById, skinId, skinDir, settings, pixelCache);
				continue;
			}

			var effX = entry.X;
			var effY = entry.Y;
			var effRot = entry.Rotation;

			if (entry.Cat == Category.Wings && (entry.PartName == "wingDL" || entry.PartName == "wingDR"))
			{
				var anchor = entry.PartName == "wingDL" ? upL : upR;
				if (anchor.HasValue)
				{
					var a = anchor.Value;
					float localX = entry.X;
					var localY = a.halfH + entry.Y;
					var rad = -a.rootRot * Mathf.Deg2Rad;
					float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
					var dx = localX * c - localY * s;
					var dy = localX * s + localY * c;
					effX = a.rootX + Mathf.RoundToInt(dx);
					effY = a.rootY + Mathf.RoundToInt(dy);
					effRot = a.rootRot + entry.Rotation;
				}
			}

			var side = entry.ZOrder >= 0 ? 'F' : 'B';
			var actualBase = ResolveActualPartName(skinDir, entry.Cat, entry.PartName);
			Pixels pix = default;
			var renderedName = actualBase;

			foreach (var candidate in EnumerateSidedCandidatesByLemma(actualBase, side))
			{
				pix = LoadPngCached(Path.Combine(skinDir, CategoryDir(entry.Cat), candidate + ".png"), pixelCache);
				if (pix.W > 0)
				{
					renderedName = candidate;
					break;
				}
			}
			if (pix.W == 0)
			{
				pix = LoadPngCached(Path.Combine(skinDir, CategoryDir(entry.Cat), actualBase + ".png"), pixelCache);
			}
			if (pix.W == 0)
			{
				continue;
			}

			var centerX = CompositeW / 2 + effX;
			var centerY = CompositeH / 2 + effY;
			BlitWithRotation(canvas, CompositeW, CompositeH, pix.Rgba, pix.W, pix.H,
				centerX, centerY, effRot, entry.FlipX);

			SkinPreviewZones.Render(canvas, CompositeW, CompositeH,
				skinDir, CategoryDir(entry.Cat), renderedName,
				pix.W, pix.H, centerX, centerY, effRot, entry.FlipX, 0f);
		}
		return canvas;
	}

	/// <summary>按词干生成侧向贴图候选：后侧 B 对支持 Dune *Alt 的四肢（含 Hand）优先查 *Alt 再查 *B。</summary>
	private static IEnumerable<string> EnumerateSidedCandidatesByLemma(string actualBase, char side)
	{
		if (string.IsNullOrEmpty(actualBase) || (side != 'F' && side != 'B'))
		{
			yield break;
		}

		if (actualBase.EndsWith("Alt", StringComparison.OrdinalIgnoreCase))
		{
			yield break;
		}

		var isDuneBase = actualBase.StartsWith("dune", StringComparison.OrdinalIgnoreCase);
		string[] altLemmas = { "UpArm", "DownArm", "Hand", "Thigh" };
		for (var i = 0; i < altLemmas.Length; i++)
		{
			if (actualBase.EndsWith(altLemmas[i], StringComparison.OrdinalIgnoreCase))
			{
				// 仅 Dune 原生后侧四肢采用 *Alt 命名，避免无前缀通用包同时存在 UpArm/UpArmAlt 时与游戏内表现分叉。
				if (side == 'B' && isDuneBase)
				{
					yield return actualBase + "Alt";
				}

				yield return actualBase + side;
				yield break;
			}
		}

		string[] sideOnlyLemmas = { "Crus", "Foot" };
		for (var i = 0; i < sideOnlyLemmas.Length; i++)
		{
			if (actualBase.EndsWith(sideOnlyLemmas[i], StringComparison.OrdinalIgnoreCase))
			{
				yield return actualBase + side;
				yield break;
			}
		}

		if (actualBase.Equals("mildownarm", StringComparison.OrdinalIgnoreCase))
		{
			yield return actualBase + side;
		}
	}

	private static string ResolveActualPartName(string skinDir, Category cat, string defaultName)
	{
		var lemma = StripExperimentLemma(defaultName);
		if (string.IsNullOrEmpty(lemma))
		{
			return defaultName;
		}

		var defaultPath = Path.Combine(skinDir, CategoryDir(cat), defaultName + ".png");
		if (PreviewFiles.ContainsKey(Path.GetFileName(defaultPath)))
		{
			return defaultName;
		}

		var catDir = Path.Combine(skinDir, CategoryDir(cat));
		return ResolvePartNameCache.Resolve(catDir, lemma) ?? defaultName;
	}

	private static string StripExperimentLemma(string name)
	{
		const string p = "experiment";
		return name.StartsWith(p, StringComparison.Ordinal) ? name.Substring(p.Length) : name;
	}

	private static class ResolvePartNameCache
	{
		private static readonly Dictionary<string, Dictionary<string, string>> _byCatDir
			= new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

		public static string Resolve(string catDir, string lemma)
		{
			if (!_byCatDir.TryGetValue(catDir, out var map))
			{
				map = BuildMap(catDir);
				_byCatDir[catDir] = map;
			}
			return map.TryGetValue(lemma, out var name) ? name : null;
		}

		public static void Clear()
		{
			_byCatDir.Clear();
		}

		private static Dictionary<string, string> BuildMap(string catDir)
		{
			var map = new Dictionary<string, string>(StringComparer.Ordinal);
			var rank = new Dictionary<string, int>(StringComparer.Ordinal);
			string[] lemmas = { "UpArm", "DownArm", "HandF", "HandB", "Hand", "Thigh", "Crus", "Foot", "UpTorso", "DownTorso", "HeadBack", "Head", "Tail", "Nosebleed" };
			string[] eyeLemmas = { "EyeOpen", "EyeClosed", "EyeHalfClosed", "EyeSad", "EyeHappy", "EyeScared", "EyePanic", "EyeLookBack", "EyeGone", "EyeGoneHealed" };
			string[] altDerivedLemmas = { "UpArm", "DownArm", "Thigh" };
			string[] sideDerivedLemmas = { "UpArm", "DownArm", "Thigh", "Crus", "Foot" };

			foreach (var f in PreviewFiles.Keys)
			{
				if (f.EndsWith(".zones.png", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				var name = Path.GetFileNameWithoutExtension(f);
				if (string.IsNullOrEmpty(name) || name.StartsWith("R_", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				if (name.Equals("milkytorso", StringComparison.OrdinalIgnoreCase))
				{
					TryPut(map, rank, "UpTorso", name, 0);
					continue;
				}
				if (name.Equals("mildownarm", StringComparison.OrdinalIgnoreCase))
				{
					TryPut(map, rank, "DownArm", name, 0);
					continue;
				}
				if (name.EndsWith("HandAlt", StringComparison.OrdinalIgnoreCase))
				{

					TryPut(map, rank, "HandB", name, name.Length > "HandAlt".Length ? 0 : 2);
					continue;
				}
				if (name.Equals("duneEyes", StringComparison.OrdinalIgnoreCase))
				{
					TryPut(map, rank, "EyeOpen", name, 0);
					continue;
				}

				var matchedDirect = false;
				foreach (var l in lemmas)
				{
					if (name.EndsWith(l, StringComparison.OrdinalIgnoreCase))
					{
						// 物种前缀名（如 duneUpArm / experimentHandB）优先于无前缀通用名（UpArm / HandB）。
						TryPut(map, rank, l, name, name.Length > l.Length ? 0 : 1);
						matchedDirect = true;
						break;
					}
				}
				if (matchedDirect)
				{
					continue;
				}

				foreach (var l in eyeLemmas)
				{
					if (name.EndsWith(l, StringComparison.OrdinalIgnoreCase))
					{
						TryPut(map, rank, l, name, name.Length > l.Length ? 0 : 1);
						matchedDirect = true;
						break;
					}
				}
				if (matchedDirect)
				{
					continue;
				}

				// 仅有后侧或单侧图（如仅有 duneUpArmAlt.png 或 UpArmB.png、无基名图）时剥后缀反推基名，避免预览漏图。
				if (name.Length > 3 && name.EndsWith("Alt", StringComparison.OrdinalIgnoreCase))
				{
					var stem = name.Substring(0, name.Length - 3);
					if (stem.StartsWith("dune", StringComparison.OrdinalIgnoreCase))
					{
						foreach (var l in altDerivedLemmas)
						{
							if (stem.EndsWith(l, StringComparison.OrdinalIgnoreCase))
							{
								TryPut(map, rank, l, stem, 2);
								break;
							}
						}
					}
					continue;
				}

				if (name.Length >= 4)
				{
					var tail = char.ToUpperInvariant(name[name.Length - 1]);
					if (tail == 'F' || tail == 'B')
					{
						var stem = name.Substring(0, name.Length - 1);
						if (stem.Equals("mildownarm", StringComparison.OrdinalIgnoreCase))
						{
							TryPut(map, rank, "DownArm", stem, 2);
						}
						else
						{
							foreach (var l in sideDerivedLemmas)
							{
								if (stem.EndsWith(l, StringComparison.OrdinalIgnoreCase))
								{
									TryPut(map, rank, l, stem, stem.Length > l.Length ? 2 : 3);
									break;
								}
							}
						}
					}
				}
			}
			// 兼容 Dune（duneHand / duneHandAlt）与无前缀通用包（Hand）：让 DefaultAssembly 的 HandF / HandB 槽位不落空。
			if (map.TryGetValue("Hand", out var handBase))
			{
				var handFallbackRank = handBase.Length > "Hand".Length ? 2 : 3;
				TryPut(map, rank, "HandF", handBase, handFallbackRank);
				TryPut(map, rank, "HandB", handBase, handFallbackRank);
			}
			return map;
		}

		private static void TryPut(Dictionary<string, string> map, Dictionary<string, int> rank, string key, string value, int priority)
		{
			if (!rank.TryGetValue(key, out var existing) || priority < existing)
			{
				map[key] = value;
				rank[key] = priority;
			}
		}
	}

	private static void DrawAccessory(byte[] canvas, Entry entry,
		Dictionary<string, AccessoryConfigLoader.Entry> accById, string skinId, string skinDir,
		SkinSyncSettings settings, Dictionary<string, Pixels> pixelCache)
	{
		var raw = entry.PartName;
		if (string.IsNullOrEmpty(raw) || !raw.StartsWith("__acc:", StringComparison.Ordinal))
		{
			return;
		}

		raw = raw.Substring(6);

		AccessoryConfigLoader.Entry acc = null;
		var secIdx = -1;
		var hash = raw.LastIndexOf('#');
		if (hash > 0 && int.TryParse(raw.Substring(hash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedIdx))
		{
			var candidateId = raw.Substring(0, hash);
			if (accById.TryGetValue(candidateId, out var candidateAcc)
				&& candidateAcc?.SecondaryLimbs != null
				&& parsedIdx >= 0
				&& parsedIdx < candidateAcc.SecondaryLimbs.Count)
			{
				acc = candidateAcc;
				secIdx = parsedIdx;
			}
		}
		if (acc == null && !accById.TryGetValue(raw, out acc))
		{
			return;
		}

		if (acc == null)
		{
			return;
		}

		string sprite;
		int offX, offY;
		var parentRot = entry.Rotation;
		if (secIdx >= 0)
		{
			var sec = acc.SecondaryLimbs[secIdx];
			if (sec == null)
			{
				return;
			}

			sprite = sec.Sprite;
			offX = sec.OffX;
			offY = sec.OffY;
			if (AccessoryParentByLimb.TryGetValue(sec.Limb ?? "", out var secPIdx))
			{
				parentRot = DefaultAssembly[secPIdx].Rotation;
			}
		}
		else
		{
			var ov = settings != null ? settings.GetAccessoryOverride(skinId, acc.Id) : null;
			sprite = acc.Sprite;
			offX = ov?.OffX ?? acc.OffX;
			offY = ov?.OffY ?? acc.OffY;
			if (AccessoryParentByLimb.TryGetValue(acc.Limb ?? "", out var pIdx))
			{
				parentRot = DefaultAssembly[pIdx].Rotation;
			}
		}
		if (string.IsNullOrEmpty(sprite))
		{
			return;
		}

		var pix = LoadPngCached(Path.Combine(skinDir, "Accessories", sprite + ".png"), pixelCache);
		if (pix.W == 0)
		{
			return;
		}

		var parentRad = -parentRot * Mathf.Deg2Rad;
		float c = Mathf.Cos(parentRad), s = Mathf.Sin(parentRad);
		var dx = offX * c - offY * s;
		var dy = offX * s + offY * c;
		var centerX = CompositeW / 2 + entry.X + Mathf.RoundToInt(dx);
		var centerY = CompositeH / 2 + entry.Y + Mathf.RoundToInt(dy);
		BlitWithRotation(canvas, CompositeW, CompositeH, pix.Rgba, pix.W, pix.H,
			centerX, centerY, entry.Rotation, entry.FlipX);

		SkinPreviewZones.Render(canvas, CompositeW, CompositeH,
			skinDir, "Accessories", sprite,
			pix.W, pix.H, centerX, centerY, entry.Rotation, entry.FlipX, 0f);
	}
}
