using System;
using System.Collections.Generic;

namespace SkinSyncMod;

internal sealed class SkinPicture(byte[] pixels, int edge)
{
	internal static readonly SkinPicture Empty = new(new byte[4], 1);
	internal byte[] Pixels { get; } = pixels;
	internal int Edge { get; } = edge;

	internal static SkinPicture Render(Dictionary<string, byte[]> files, SkinSyncSettings settings) =>
		Crop(SkinPreviewRenderer.Preview(files, settings), SkinPreviewCanvas.CompositeW);

	// Keep a little breathing room around the silhouette, preserving the native pixel grid.
	internal static SkinPicture Crop(byte[]? rgba, int size)
	{
		if (rgba == null)
		{
			return Empty;
		}
		int left = size, bottom = size, right = -1, top = -1;
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				if (rgba[(y * size + x) * 4 + 3] == 0)
				{
					continue;
				}
				left = Math.Min(left, x);
				bottom = Math.Min(bottom, y);
				right = Math.Max(right, x);
				top = Math.Max(top, y);
			}
		}
		if (right < 0)
		{
			return Empty;
		}
		var span = Math.Max(right - left, top - bottom) + 1;
		var width = Math.Min(size, span + 2 * Math.Max(1, span / 12));
		var startX = Math.Clamp((left + right + 1 - width) / 2, 0, size - width);
		var startY = Math.Clamp((bottom + top + 1 - width) / 2, 0, size - width);
		var result = new byte[width * width * 4];
		for (var y = 0; y < width; y++)
		{
			Buffer.BlockCopy(rgba, ((y + startY) * size + startX) * 4, result, y * width * 4, width * 4);
		}
		return new SkinPicture(result, width);
	}
}
