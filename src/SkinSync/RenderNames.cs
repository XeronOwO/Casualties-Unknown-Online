using System;
using System.Collections.Generic;
using System.Linq;
using SkinSyncMod.Character;

namespace SkinSyncMod;

internal static class RenderNames
{
	internal static HashSet<string> Create()
	{
		var parts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var profile in CharacterCatalog.All)
		{
			foreach (var part in profile.Limbs.Values.Concat(profile.Faces.Values).Append(profile.Tail))
			{
				if (part != null)
				{
					Add(part.SpriteName);
					Add(part.PartKey);
				}
			}
		}
		foreach (var part in SkinPreviewCanvas.DefaultAssembly)
		{
			Add(part.PartName);
		}
		foreach (var name in WoundViewAttacher.KnownWoundSpriteNames)
		{
			Add(name);
		}
		Add("tail");
		Add("milkytorso");
		Add("mildownarm");
		return parts;

		void Add(string? input)
		{
			if (string.IsNullOrEmpty(input))
			{
				return;
			}
			var name = input!;
			foreach (var prefix in new[] { "experiment", "milky", "dune", "mil" })
			{
				if (input!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				{
					Variants(input.Substring(prefix.Length));
					break;
				}
			}
			Variants(name);
		}

		void Variants(string name)
		{
			foreach (var side in new[] { "", "B", "F", "Alt" })
			{
				parts.Add(name + side);
				parts.Add("R_" + name + side);
			}
		}
	}

}
