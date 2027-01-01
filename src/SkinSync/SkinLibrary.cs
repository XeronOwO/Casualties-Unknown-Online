using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace SkinSyncMod;

/// <summary>Local read boundary. Only recognised rendering resources leave this class.</summary>
internal static class SkinLibrary
{
	private static readonly HashSet<string> Configs = new(StringComparer.OrdinalIgnoreCase)
	{
		"accessories.json", "wings.json", "blood.json", "baseSizes.json",
	};
	private static readonly HashSet<string> Species = new(StringComparer.OrdinalIgnoreCase) { "Experiment", "Exp", "Milky", "Dune" };
	private static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase) { "menu", "backups", "layers" };
	private static readonly EnumerationOptions Options = new()
	{
		AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System,
		IgnoreInaccessible = true,
	};

	internal static Dictionary<string, string> Scan(string root)
	{
		var result = new Dictionary<string, string>(StringComparer.Ordinal);
		if (!Directory.Exists(root))
		{
			return result;
		}
		foreach (var dir in Directories(root).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
		{
			var name = Path.GetFileName(dir);
			if (name.Length > 128)
			{
				continue;
			}
			var children = Directories(dir).Take(2).ToArray();
			var actual = children.Length == 1 && !HasRootContent(dir)
				&& HasRootContent(children[0]) ? children[0] : dir;
			result.Add(name, actual);
		}
		return result;
	}

	private static bool HasRootContent(string path) => Directory.EnumerateFiles(path, "*.png", Options).Any()
		|| Directories(path).Any(d => Path.GetFileName(d).ToLowerInvariant() is "body" or "head" or "wings" or "accessories");

	private static IEnumerable<string> Directories(string path) =>
		Directory.EnumerateDirectories(path, "*", Options).Where(d => Path.GetFileName(d)[0] is not ('.' or '_')
			&& !Skip.Contains(Path.GetFileName(d)));

	private static IEnumerable<string> Enumerate(string path, int depth)
	{
		foreach (var file in Directory.EnumerateFiles(path, "*", Options))
		{
			yield return file;
		}
		if (depth < 5)
		{
			foreach (var child in Directories(path))
			{
				foreach (var file in Enumerate(child, depth + 1))
				{
					yield return file;
				}
			}
		}
	}

	internal static bool ValidKey(string key)
	{
		var parts = key.Split('/');
		var leaf = parts[^1];
		if (!SkinMetadata.SafeIdentifier(leaf))
		{
			return false;
		}
		if (parts.Length == 1)
		{
			return Configs.Contains(leaf) || leaf.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
				|| leaf.EndsWith(".zones.json", StringComparison.OrdinalIgnoreCase);
		}
		return leaf.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
			&& ((parts.Length == 2 && parts[0] is "Blood" or "WoundView")
				|| (parts.Length == 3 && parts[0] == "WoundView" && Species.Contains(parts[1])));
	}

	internal static byte[] Read(string dir, HashSet<string> parts)
	{
		var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
		var paths = Enumerate(dir, 0).Take(4096).OrderBy(p => SkinPathResolver.GetSkinRelPathPriority(Path.GetRelativePath(dir, p)))
			.ThenBy(p => p, StringComparer.Ordinal).ToArray();
		var allowed = new HashSet<string>(parts, StringComparer.OrdinalIgnoreCase);
		allowed.UnionWith(new[] { "wingUL", "wingDL", "wingUR", "wingDR" });
		var bytes = SkinBundle.ByteLimit;
		foreach (var path in paths.Where(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
			.OrderBy(p => Path.GetFileName(p).EndsWith(".zones.json", StringComparison.OrdinalIgnoreCase)))
		{
			var name = Path.GetFileName(path);
			if (!ValidKey(name) || files.ContainsKey(name)
				|| (!Configs.Contains(name) && !allowed.Contains(name[..^11])))
			{
				continue;
			}
			var json = SkinMetadata.Normalize(name, ReadLimited(path));
			if (name.Equals("accessories.json", StringComparison.OrdinalIgnoreCase))
			{
				var entries = JArray.Parse(Encoding.UTF8.GetString(json));
				foreach (var item in entries.SelectTokens("$..sprite"))
				{
					allowed.Add(item.ToString());
				}
			}
			if (name.EndsWith(".zones.json", StringComparison.OrdinalIgnoreCase))
			{
				var zones = JObject.Parse(Encoding.UTF8.GetString(json));
				foreach (var frame in zones.SelectTokens("$.zones[*].animation.frames[*]"))
				{
					allowed.Add(frame.ToString());
				}
			}
			Add(name, json);
		}
		foreach (var path in paths.Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
		{
			var leaf = Path.GetFileName(path);
			var stem = Path.GetFileNameWithoutExtension(path);
			var segments = Path.GetRelativePath(dir, path).Split(Path.DirectorySeparatorChar);
			var key = leaf;
			if (segments.Contains("WoundView", StringComparer.OrdinalIgnoreCase))
			{
				if (!WoundViewAttacher.KnownWoundSpriteNames.Contains(stem))
				{
					continue;
				}
				var species = segments.FirstOrDefault(Species.Contains);
				key = "WoundView/" + (species == null ? "" : species + "/") + leaf;
			}
			else if (segments.Contains("Blood", StringComparer.OrdinalIgnoreCase)
				&& stem.ToLowerInvariant() is "bloodparticle" or "limbblood" or "nosebleed")
			{
				key = "Blood/" + leaf;
			}
			else if (!allowed.Contains(stem) && !(stem.EndsWith(".zones", StringComparison.OrdinalIgnoreCase)
				&& files.ContainsKey(stem + ".json")))
			{
				continue;
			}
			if (ValidKey(key) && !files.ContainsKey(key))
			{
				Add(key, SkinAssets.Image(ReadLimited(path)));
			}
		}
		if (files.TryGetValue("baseSizes.json", out var sizes))
		{
			var data = JObject.Parse(Encoding.UTF8.GetString(sizes));
			if (data["entries"] is JObject entries)
			{
				var used = new HashSet<string>(files.Keys.Select(path => Path.GetFileNameWithoutExtension(path)), StringComparer.OrdinalIgnoreCase);
				foreach (var entry in entries.Properties().Where(p => !used.Contains(p.Name) && !used.Contains(Path.GetFileNameWithoutExtension(p.Name))).ToArray())
				{
					entry.Remove();
				}
				files["baseSizes.json"] = Encoding.UTF8.GetBytes(data.ToString());
			}
		}
		return SkinBundle.Encode(files);

		void Add(string key, byte[] data)
		{
			bytes -= data.Length;
			if (bytes < 0 || files.Count >= SkinBundle.EntryLimit)
			{
				throw new InvalidDataException();
			}
			files.Add(key, data);
		}
	}

	private static byte[] ReadLimited(string path)
	{
		using var stream = File.OpenRead(path);
		if (stream.Length > SkinBundle.FileLimit)
		{
			throw new InvalidDataException();
		}
		using var reader = new BinaryReader(stream);
		return reader.ReadBytes((int)stream.Length);
	}
}
