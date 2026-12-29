using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CasualtiesCraft;

/// <summary>Share each draw frame among all copies of the same bow. The resting sprite belongs to CUO.</summary>
internal sealed class BowArtwork
{
	private readonly Dictionary<string, Sprite> _cache = [];

	internal Sprite Get(BowProfile bow, int frame, Sprite resting)
	{
		if (frame == 0)
		{
			return resting;
		}
		var name = $"{bow.Art}_{frame + 1}.png";
		if (_cache.TryGetValue(name, out var sprite))
		{
			return sprite;
		}
		using var stream = typeof(Catalog).Assembly.GetManifestResourceStream(name)
			?? throw new InvalidDataException($"Missing draw frame {name}.");
		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);
		var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
		if (!ImageConversion.LoadImage(texture, buffer.ToArray(), markNonReadable: false))
		{
			Object.Destroy(texture);
			throw new InvalidDataException($"Invalid draw frame {name}.");
		}
		texture.filterMode = FilterMode.Point;
		sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
			new Vector2(0.5f, 0.5f), resting.pixelsPerUnit, 0, SpriteMeshType.FullRect);
		sprite.name = name;
		_cache.Add(name, sprite);
		return sprite;
	}

	internal void Clear()
	{
		foreach (var sprite in _cache.Values)
		{
			Object.Destroy(sprite.texture);
			Object.Destroy(sprite);
		}
		_cache.Clear();
	}
}
