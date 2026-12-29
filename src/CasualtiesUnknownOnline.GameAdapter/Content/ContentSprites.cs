using System;
using System.Collections.Generic;
using System.Reflection;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>Resolves each content kind against the registering assembly, never the DTO's assembly.</summary>
internal sealed class ContentSprites(ILogger log, bool usedByBreakParticles = false) : IDisposable
{
	private readonly Dictionary<string, Assembly> _owners = [];
	private readonly Dictionary<(Assembly Owner, string Name), Texture2D?> _images = [];
	private readonly Dictionary<(Assembly Owner, string Name, int Scale), Sprite> _sprites = [];

	internal void Bind(ModContentRegistration registration)
	{
		if (registration.OwnerAssembly is { } assembly)
		{
			_owners.Add(registration.Definition.Id, assembly);
		}
	}

	internal Sprite? Load(string id, string path)
	{
		if (!path.StartsWith("embedded:", StringComparison.Ordinal))
		{
			return Resources.Load<Sprite>(path);
		}
		if (!_owners.TryGetValue(id, out var owner)
			|| !ModSprite.TryParseEmbedded(path, out var name, out var scale))
		{
			return null;
		}

		var key = (owner, name, scale);
		if (_sprites.TryGetValue(key, out var cached) && cached != null)
		{
			return cached;
		}
		if (!_images.TryGetValue((owner, name), out var texture))
		{
			texture = LoadImage(owner, name, log, usedByBreakParticles);
			_images[(owner, name)] = texture;
		}
		if (texture == null)
		{
			return null;
		}

		var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
			new Vector2(0.5f, 0.5f), scale, 0, SpriteMeshType.FullRect);
		if (sprite != null)
		{
			sprite.name = name;
			sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
			_sprites[key] = sprite;
		}
		return sprite;
	}

	internal static Texture2D? LoadImage(Assembly owner, string name, ILogger log, bool usedByBreakParticles = false)
	{
		Texture2D? image = null;
		try
		{
			if (ModPngResource.Read(owner, name) is { } bytes)
			{
				image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
				// Native break particles sample the pixels when the object is destroyed,
				// long after the renderer uploaded its texture.
				if (ImageConversion.LoadImage(image, bytes, markNonReadable: !usedByBreakParticles))
				{
					image.filterMode = FilterMode.Point;
					image.wrapMode = TextureWrapMode.Clamp;
					image.hideFlags = HideFlags.DontUnloadUnusedAsset;
					return image;
				}
			}
		}
		catch (Exception ex)
		{
			log.LogWarning(ex, "Could not decode embedded mod image {Name}.", name);
		}
		if (image != null)
		{
			Object.Destroy(image);
		}
		return null;
	}

	public void Dispose()
	{
		foreach (var sprite in _sprites.Values)
		{
			if (sprite != null)
			{
				Object.Destroy(sprite);
			}
		}
		foreach (var texture in _images.Values)
		{
			if (texture != null)
			{
				Object.Destroy(texture);
			}
		}
		_owners.Clear();
		_sprites.Clear();
		_images.Clear();
	}
}
