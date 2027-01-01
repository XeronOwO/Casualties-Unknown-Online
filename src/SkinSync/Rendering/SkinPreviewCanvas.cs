// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using Object = UnityEngine.Object;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

using static SkinSyncMod.SkinPreviewRenderer;

namespace SkinSyncMod;

internal static class SkinPreviewCanvas
{
	public const int CompositeW = 100;
	public const int CompositeH = 100;

	internal enum Category { Body, Head, Wings, Accessories }

	internal struct Entry
	{
		public string PartName;
		public Category Cat;
		public int X;
		public int Y;
		public int ZOrder;
		public bool FlipX;
		public float Rotation;
	}

	internal struct WingPiece
	{
		public int X;
		public int Y;
		public float Rotation;
		public int ZOrder;
	}

	internal struct Pixels
	{
		public int W;
		public int H;
		public byte[] Rgba;
	}

	internal struct AccVirtual
	{
		public string Tag;
		public int X;
		public int Y;
		public float Rotation;
		public int ZOrder;
		public bool FlipX;
	}

	internal static readonly Entry[] DefaultAssembly =
	{
		new Entry { PartName = "experimentUpArm",     Cat = Category.Body,  X =   1, Y = -11, Rotation = 276f, ZOrder = -50 },
		new Entry { PartName = "experimentDownArm",   Cat = Category.Body,  X =  -2, Y =  -5, Rotation =   2f, ZOrder = -60 },
		new Entry { PartName = "experimentHandB",     Cat = Category.Body,  X =  -1, Y =   2, Rotation =  28f, ZOrder = -40 },
		new Entry { PartName = "experimentThigh",     Cat = Category.Body,  X =  -3, Y =   2, Rotation = 322f, ZOrder = -10 },
		new Entry { PartName = "experimentCrus",      Cat = Category.Body,  X =  -9, Y =   6, Rotation = 281f, ZOrder = -20 },
		new Entry { PartName = "experimentFoot",      Cat = Category.Body,  X = -14, Y =  10, Rotation = 337f, ZOrder = -30 },
		new Entry { PartName = "experimentDownTorso", Cat = Category.Body,  X =   1, Y =  -3, Rotation = 331f, ZOrder =  10 },
		new Entry { PartName = "experimentUpTorso",   Cat = Category.Body,  X =   6, Y = -10, Rotation = 322f, ZOrder =  20 },
		new Entry { PartName = "experimentTail",      Cat = Category.Body,  X =   0, Y =   3, Rotation =   1f, ZOrder =   0 },
		new Entry { PartName = "experimentThigh",     Cat = Category.Body,  X =   2, Y =   1, Rotation =  55f, ZOrder = 100 },
		new Entry { PartName = "experimentCrus",      Cat = Category.Body,  X =   3, Y =   5, Rotation = 316f, ZOrder =  90 },
		new Entry { PartName = "experimentFoot",      Cat = Category.Body,  X =   1, Y =  12, Rotation =  16f, ZOrder =  80 },
		new Entry { PartName = "experimentUpArm",     Cat = Category.Body,  X =   3, Y =  -8, Rotation = 324f, ZOrder = 150 },
		new Entry { PartName = "experimentDownArm",   Cat = Category.Body,  X =   6, Y =  -1, Rotation =  58f, ZOrder = 160 },
		new Entry { PartName = "experimentHandF",     Cat = Category.Body,  X =  12, Y =   2, Rotation =  70f, ZOrder = 170 },
		new Entry { PartName = "wingUL",              Cat = Category.Wings, X =  -2, Y =  -8, Rotation = 314f, ZOrder =   5 },
		new Entry { PartName = "wingDL",              Cat = Category.Wings, X =  -1, Y = -10, Rotation =   0f, ZOrder =   4 },
		new Entry { PartName = "wingUR",              Cat = Category.Wings, X =  -2, Y =  -9, Rotation = 318f, ZOrder =   5 },
		new Entry { PartName = "wingDR",              Cat = Category.Wings, X =   0, Y = -12, Rotation =   0f, ZOrder =   4 },
		new Entry { PartName = "experimentHeadBack",  Cat = Category.Head,  X =  10, Y = -19, Rotation = 347f, ZOrder =  50 },
		new Entry { PartName = "experimentEyeOpen",   Cat = Category.Head,  X =  10, Y = -19, Rotation = 347f, ZOrder =  53 },
	};

	// 字典值对应 DefaultAssembly 数组下标（无 F/B 后缀的泛指肢体默认映射到前景侧 F）。
	internal static readonly Dictionary<string, int> AccessoryParentByLimb = new Dictionary<string, int>(StringComparer.Ordinal)
	{
		{ "Head",      20 },
		{ "UpTorso",    7 },
		{ "DownTorso",  6 },
		{ "Tail",       8 },
		{ "UpArmF",    12 }, { "DownArmF", 13 }, { "HandF", 14 },
		{ "ThighF",     9 }, { "CrusF",    10 }, { "FootF", 11 },
		{ "UpArmB",     0 }, { "DownArmB",  1 }, { "HandB",  2 },
		{ "ThighB",     3 }, { "CrusB",     4 }, { "FootB",  5 },
		{ "UpArm",     12 }, { "DownArm",  13 }, { "Hand",  14 },
		{ "Thigh",      9 }, { "Crus",     10 }, { "Foot",  11 },
	};

	internal static string CategoryDir(Category c)
	{
		switch (c)
		{
			case Category.Body: return "Body";
			case Category.Head: return "Head";
			case Category.Wings: return "Wings";
			case Category.Accessories: return "Accessories";
			default: return "Body";
		}
	}

	internal static Dictionary<string, WingPiece> LoadWings(string skinDir)
	{
		var res = new Dictionary<string, WingPiece>(StringComparer.Ordinal);
		foreach (var e in DefaultAssembly)
		{
			if (e.Cat != Category.Wings)
			{
				continue;
			}

			res[e.PartName] = new WingPiece { X = e.X, Y = e.Y, Rotation = e.Rotation, ZOrder = e.ZOrder };
		}
		try
		{
			var cfg = SkinSprites.LoadJsonFromMemoryPack(skinDir, "wings.json", WingsConfigLoader.Parse) ?? WingsConfigLoader.Defaults();
			if (cfg == null)
			{
				return res;
			}

			res["wingUL"] = ToWingPiece(cfg.WingUL);
			res["wingUR"] = ToWingPiece(cfg.WingUR);
			res["wingDL"] = ToWingPiece(cfg.WingDL);
			res["wingDR"] = ToWingPiece(cfg.WingDR);
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("SkinPreviewRenderer");
		}
		return res;
	}

	private static WingPiece ToWingPiece(WingsConfigLoader.Piece p)
	{
		return new WingPiece { X = p.X, Y = p.Y, Rotation = p.Rotation, ZOrder = p.ZOrder };
	}

	/// <summary>读取 PNG 文件、校验宽高上限并解码为左上原点的 RGBA8 字节数组。</summary>
	internal static Pixels LoadPng(string path)
	{
		var p = new Pixels();
		if (string.IsNullOrEmpty(path) || !PreviewFiles.ContainsKey(Path.GetFileName(path)))
		{
			return p;
		}

		try
		{
			var bytes = PreviewFiles[Path.GetFileName(path)];
			if (!SkinAssets.IsPngDimensionsSafe(bytes, path))
			{
				return p;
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
					return p;
				}

				p.W = tex.width;
				p.H = tex.height;
				var cols = tex.GetPixels32();
				p.Rgba = new byte[p.W * p.H * 4];
				for (var y = 0; y < p.H; y++)
				{
					var srcRow = (p.H - 1 - y) * p.W;
					var dstRow = y * p.W;
					for (var x = 0; x < p.W; x++)
					{
						var s = srcRow + x;
						var d = (dstRow + x) * 4;
						var c = cols[s];
						p.Rgba[d] = c.r;
						p.Rgba[d + 1] = c.g;
						p.Rgba[d + 2] = c.b;
						p.Rgba[d + 3] = c.a;
					}
				}
			}
			finally
			{
				Object.Destroy(tex);
			}
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("SkinPreviewRenderer");
		}
		return p;
	}

	internal static Pixels LoadPngCached(string path, Dictionary<string, Pixels> pixelCache)
	{
		if (string.IsNullOrEmpty(path))
		{
			return default;
		}

		if (pixelCache.TryGetValue(path, out var cached))
		{
			return cached;
		}

		var loaded = LoadPng(path);
		pixelCache[path] = loaded;
		return loaded;
	}

	/// <summary>将源像素按给定角度与镜像参数最近邻旋转混合到目标画布。</summary>
	internal static void BlitWithRotation(byte[] canvas, int canvasW, int canvasH,
		byte[] src, int srcW, int srcH, int centerX, int centerY, float rotationDeg, bool flipX)
	{
		if (srcW <= 0 || srcH <= 0 || src == null)
		{
			return;
		}

		var rad = -(rotationDeg * Mathf.Deg2Rad);
		var cosR = Mathf.Cos(rad);
		var sinR = Mathf.Sin(rad);
		var halfW = srcW * 0.5f;
		var halfH = srcH * 0.5f;

		float minDx = float.PositiveInfinity, maxDx = float.NegativeInfinity;
		float minDy = float.PositiveInfinity, maxDy = float.NegativeInfinity;
		float[,] corners =
		{
			{ -halfW, -halfH }, { halfW, -halfH },
			{ -halfW,  halfH }, { halfW,  halfH },
		};
		for (var i = 0; i < 4; i++)
		{
			float cx = corners[i, 0], cy = corners[i, 1];
			var dx = cx * cosR - cy * sinR;
			var dy = cx * sinR + cy * cosR;
			if (dx < minDx)
			{
				minDx = dx;
			}

			if (dx > maxDx)
			{
				maxDx = dx;
			}

			if (dy < minDy)
			{
				minDy = dy;
			}

			if (dy > maxDy)
			{
				maxDy = dy;
			}
		}
		var dxStart = Mathf.FloorToInt(centerX + minDx);
		var dyStart = Mathf.FloorToInt(centerY + minDy);
		var dxEnd = Mathf.CeilToInt(centerX + maxDx);
		var dyEnd = Mathf.CeilToInt(centerY + maxDy);

		var invCos = cosR;
		var invSin = -sinR;

		for (var dy = dyStart; dy <= dyEnd; dy++)
		{
			if (dy < 0 || dy >= canvasH)
			{
				continue;
			}

			float ry = dy - centerY;
			for (var dx = dxStart; dx <= dxEnd; dx++)
			{
				if (dx < 0 || dx >= canvasW)
				{
					continue;
				}

				float rx = dx - centerX;
				var srcXF = rx * invCos - ry * invSin + halfW;
				var srcYF = rx * invSin + ry * invCos + halfH;
				var sx = Mathf.FloorToInt(srcXF);
				var sy = Mathf.FloorToInt(srcYF);
				if (sx < 0 || sy < 0 || sx >= srcW || sy >= srcH)
				{
					continue;
				}

				if (flipX)
				{
					sx = srcW - 1 - sx;
				}

				var sBase = (sy * srcW + sx) * 4;
				int sa = src[sBase + 3];
				if (sa == 0)
				{
					continue;
				}

				int sr = src[sBase];
				int sg = src[sBase + 1];
				int sb = src[sBase + 2];
				var dBase = (dy * canvasW + dx) * 4;
				int dr = canvas[dBase];
				int dg = canvas[dBase + 1];
				int db = canvas[dBase + 2];
				int da = canvas[dBase + 3];
				var dstFactor = (da * (255 - sa) + 127) / 255;
				var outA = sa + dstFactor;
				if (outA == 0)
				{
					continue;
				}

				var half = outA / 2;
				canvas[dBase] = (byte)Mathf.Min(255, (sr * sa + dr * dstFactor + half) / outA);
				canvas[dBase + 1] = (byte)Mathf.Min(255, (sg * sa + dg * dstFactor + half) / outA);
				canvas[dBase + 2] = (byte)Mathf.Min(255, (sb * sa + db * dstFactor + half) / outA);
				canvas[dBase + 3] = (byte)Mathf.Min(255, outA);
			}
		}
	}

	/// <summary>合成皮肤站立姿态到 100x100 RGBA8 缓冲区。</summary>
}
