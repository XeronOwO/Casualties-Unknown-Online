// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using UnityEngine;

namespace SkinSyncMod;

internal sealed class TailProfile(Vector2[] uv, float[] half, float[] center)
{
	private readonly Vector2[] _uvs = uv;
	private readonly float[] _segHalf = half;
	private readonly float[] _segCenter = center;
	internal float AxisLength;
	internal float HalfWidth;
	internal float SegmentLength;
	internal bool BuildProfileFromPixels(Sprite sprite, bool axisIsHorizontal, int n)
	{
		var tex = sprite.texture;
		Color32[] pixels;
		try { pixels = tex.GetPixels32(); }
		catch (Exception)
		{
			SkinDiagnostics.Warn("TailFlowDeform");
			return false;
		}

		var texRect = sprite.textureRect;
		var rx = Mathf.RoundToInt(texRect.x);
		var ry = Mathf.RoundToInt(texRect.y);
		var rw = Mathf.RoundToInt(texRect.width);
		var rh = Mathf.RoundToInt(texRect.height);
		if (rw <= 0 || rh <= 0)
		{
			return false;
		}

		var texW = tex.width;
		float texWf = tex.width;
		float texHf = tex.height;
		var ppu = sprite.pixelsPerUnit;

		var axisCount = axisIsHorizontal ? rw : rh;
		var crossCount = axisIsHorizontal ? rh : rw;

		int firstAxis = -1, lastAxis = -1;
		for (var a = 0; a < axisCount; a++)
		{
			if (AxisLineHasPixel(pixels, texW, rx, ry, axisIsHorizontal, a, crossCount))
			{
				if (firstAxis < 0)
				{
					firstAxis = a;
				}

				lastAxis = a;
			}
		}
		if (firstAxis < 0)
		{
			return false;
		}

		var pivotAxisPx = (axisIsHorizontal ? sprite.pivot.x : sprite.pivot.y) - (axisIsHorizontal ? texRect.x : texRect.y);
		var rootAtLow = Mathf.Abs(firstAxis - pivotAxisPx) <= Mathf.Abs(lastAxis - pivotAxisPx);

		var contentLenPx = lastAxis - firstAxis + 1;
		AxisLength = contentLenPx / ppu;
		SegmentLength = AxisLength / n;

		var pivotCrossPx = (axisIsHorizontal ? sprite.pivot.y : sprite.pivot.x) - (axisIsHorizontal ? texRect.y : texRect.x);

		for (var i = 0; i <= n; i++)
		{
			var tt = (float)i / n;
			var axisPx = rootAtLow
				? firstAxis + Mathf.RoundToInt(tt * (contentLenPx - 1))
				: lastAxis - Mathf.RoundToInt(tt * (contentLenPx - 1));

			int lo, hi;
			ScanCrossExtent(pixels, texW, rx, ry, axisIsHorizontal, axisPx, crossCount, out lo, out hi);
			if (hi < lo)
			{
				_segHalf[i] = 0f;
				_segCenter[i] = 0f;
			}
			else
			{
				var crossMidPx = (lo + hi + 1) * 0.5f;
				_segHalf[i] = ((hi - lo + 1) * 0.5f) / ppu;
				_segCenter[i] = (crossMidPx - pivotCrossPx) / ppu;
			}

			float axisUV, crossLoUV, crossHiUV;
			if (axisIsHorizontal)
			{
				axisUV = (rx + axisPx + 0.5f) / texWf;
				crossLoUV = (hi < lo ? ry : ry + lo) / texHf;
				crossHiUV = (hi < lo ? ry + crossCount : ry + hi + 1) / texHf;
				_uvs[i * 2 + 0] = new Vector2(axisUV, crossLoUV);
				_uvs[i * 2 + 1] = new Vector2(axisUV, crossHiUV);
			}
			else
			{
				axisUV = (ry + axisPx + 0.5f) / texHf;
				crossLoUV = (hi < lo ? rx : rx + lo) / texWf;
				crossHiUV = (hi < lo ? rx + crossCount : rx + hi + 1) / texWf;
				_uvs[i * 2 + 0] = new Vector2(crossLoUV, axisUV);
				_uvs[i * 2 + 1] = new Vector2(crossHiUV, axisUV);
			}
		}

		// 以根端偏移归零，保证尾根贴合挂载锚点并保留段间相对曲率。
		var baseCenter = _segCenter[0];
		for (var i = 0; i <= n; i++)
		{
			_segCenter[i] -= baseCenter;
		}

		return true;
	}

	private static bool AxisLineHasPixel(Color32[] pixels, int texW, int rx, int ry, bool axisIsHorizontal, int a, int crossCount)
	{
		for (var c = 0; c < crossCount; c++)
		{
			var px = axisIsHorizontal ? rx + a : rx + c;
			var py = axisIsHorizontal ? ry + c : ry + a;
			if (pixels[py * texW + px].a > 10)
			{
				return true;
			}
		}
		return false;
	}

	private static void ScanCrossExtent(Color32[] pixels, int texW, int rx, int ry, bool axisIsHorizontal, int a, int crossCount, out int lo, out int hi)
	{
		lo = int.MaxValue; hi = int.MinValue;
		for (var c = 0; c < crossCount; c++)
		{
			var px = axisIsHorizontal ? rx + a : rx + c;
			var py = axisIsHorizontal ? ry + c : ry + a;
			if (pixels[py * texW + px].a > 10)
			{
				if (c < lo)
				{
					lo = c;
				}

				if (c > hi)
				{
					hi = c;
				}
			}
		}
		if (hi < lo) { lo = 0; hi = -1; }
	}

	internal void BuildFallbackProfile(Bounds bounds, bool axisIsHorizontal, int n, Texture2D tex, Rect texRect)
	{
		if (axisIsHorizontal)
		{
			AxisLength = bounds.size.x;
			HalfWidth = bounds.extents.y;
		}
		else
		{
			AxisLength = bounds.size.y;
			HalfWidth = bounds.extents.x;
		}
		SegmentLength = AxisLength / n;

		var u0 = texRect.x / tex.width;
		var u1 = (texRect.x + texRect.width) / tex.width;
		var v0n = texRect.y / tex.height;
		var v1n = (texRect.y + texRect.height) / tex.height;
		for (var i = 0; i <= n; i++)
		{
			var t = (float)i / n;
			_segHalf[i] = HalfWidth;
			_segCenter[i] = 0f;
			if (axisIsHorizontal)
			{
				var u = Mathf.Lerp(u1, u0, t);
				_uvs[i * 2 + 0] = new Vector2(u, v0n);
				_uvs[i * 2 + 1] = new Vector2(u, v1n);
			}
			else
			{
				var v = Mathf.Lerp(v1n, v0n, t);
				_uvs[i * 2 + 0] = new Vector2(u0, v);
				_uvs[i * 2 + 1] = new Vector2(u1, v);
			}
		}
	}

}
