using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using CasualtiesUnknownOnline.Abstractions;
using Mono.Cecil;
using FilePath = System.IO.Path;

namespace CasualtiesUnknownOnline.ModTool;

internal sealed record PluginFile(string Path, string Name, string Sha256, List<PluginFile.Declaration> Mods, List<string> Plugins)
{
	internal sealed record Declaration(string Type, string Id, string? Namespace);

	internal static PluginFile Read(string path)
	{
		using var stream = File.OpenRead(path);
		var hash = Convert.ToHexString(SHA256.HashData(stream));
		stream.Position = 0;
		using var module = ModuleDefinition.ReadModule(stream);
		var result = new PluginFile(FilePath.GetFullPath(path), module.Assembly.Name.Name, hash, [], []);
		foreach (var type in module.GetTypes())
		{
			foreach (var attribute in type.CustomAttributes)
			{
				if (attribute.AttributeType.FullName == typeof(CuoModAttribute).FullName)
				{
					var ns = attribute.Properties.FirstOrDefault(p => p.Name == nameof(CuoModAttribute.Namespace)).Argument.Value as string;
					result.Mods.Add(new Declaration(type.FullName, (string)attribute.ConstructorArguments[0].Value, ns));
				}
				else if (attribute.AttributeType.FullName == "BepInEx.BepInPlugin" && !type.IsAbstract && type.IsClass)
				{
					result.Plugins.Add((string)attribute.ConstructorArguments[0].Value);
				}
			}
		}
		return result;
	}

	internal void Pack(string output, string? folder)
	{
		if (!FilePath.GetExtension(Path).Equals(".dll", StringComparison.OrdinalIgnoreCase)
			|| Plugins.Count == 0 || Plugins.Any(string.IsNullOrWhiteSpace) || Plugins.Distinct().Count() != Plugins.Count)
		{
			throw new InvalidDataException("Expected unique [BepInPlugin] GUIDs. Build the plugin with -p:GameDir=<game folder>.");
		}
		if (folder != null)
		{
			foreach (var path in Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories))
			{
				if (StringComparer.OrdinalIgnoreCase.Equals(FilePath.GetFileName(Path), FilePath.GetFileName(path)))
				{
					throw new IOException($"Plugin filename in use: {path}");
				}
				PluginFile other;
				try
				{
					other = Read(path);
				}
				catch (BadImageFormatException)
				{
					continue; // Native plugins have no managed declarations.
				}
				if (StringComparer.OrdinalIgnoreCase.Equals(Name, other.Name) || Plugins.Intersect(other.Plugins).Any()
					|| Mods.Any(m => other.Mods.Any(o => m.Id == o.Id || (m.Namespace != null && m.Namespace == o.Namespace))))
				{
					throw new IOException($"Assembly, plugin GUID, CUO mod ID or content namespace conflicts with {path}.");
				}
			}
		}
		using var input = File.OpenRead(Path);
		if (Convert.ToHexString(SHA256.HashData(input)) != Sha256)
		{
			throw new IOException("The assembly changed during validation. Rebuild and run pack again.");
		}
		input.Position = 0;
		using var archive = ZipFile.Open(output, ZipArchiveMode.Create);
		var entry = archive.CreateEntry("BepInEx/plugins/" + FilePath.GetFileName(Path));
		entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
		using var destination = entry.Open();
		input.CopyTo(destination);
	}
}
