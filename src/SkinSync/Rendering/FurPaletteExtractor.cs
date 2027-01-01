using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SkinSyncMod;

// Sample a bounded set of opaque pixels on the already loaded sprite. Never
// trigger emission, a GPU readback or a disk read from an impact callback.
internal static class FurPaletteExtractor
{
	private static readonly Dictionary<string, Color[]> Palettes = new();

	internal static void Invalidate(string key) => Palettes.Remove(key);

	internal static Color[] TryGetPalette(string key)
	{
		if (Palettes.TryGetValue(key, out var cached))
		{
			return cached;
		}
		var sprites = SkinApplier.GetSpriteDict(key);
		if (sprites == null)
		{
			return [];
		}
		var counts = new Dictionary<Color32, int>();
		var seen = 0;
		foreach (var pair in sprites)
		{
			if (!pair.Key.Contains("head", StringComparison.OrdinalIgnoreCase)
				&& !pair.Key.Contains("torso", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (pair.Value == null || pair.Value.texture is not { isReadable: true } texture)
			{
				continue;
			}
			var stride = Math.Max(1, Math.Max(texture.width, texture.height) / 24);
			for (var y = 0; y < texture.height; y += stride)
			{
				for (var x = 0; x < texture.width; x += stride)
				{
					Color32 pixel = texture.GetPixel(x, y);
					if (pixel.a >= 192 && pixel.r + pixel.g + pixel.b > 48)
					{
						pixel.a = 255;
						counts.TryGetValue(pixel, out var count);
						counts[pixel] = count + 1;
					}
				}
			}
			if (++seen == 3)
			{
				break;
			}
		}
		return Palettes[key] = counts.OrderByDescending(pair => pair.Value)
			.Take(2).Select(pair => (Color)pair.Key).ToArray();
	}
}
