using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.ModTool;

internal static class Starter
{
	internal static void Create(string folder, string id)
	{
		if (!Regex.IsMatch(id, @"\A[a-z][a-z0-9_]*(?:\.[a-z][a-z0-9_]*)+\z") || id.Length > 100)
		{
			throw new ArgumentException("Use a dotted project ID such as org.example.custody.");
		}
		if (Directory.Exists(folder) || File.Exists(folder))
		{
			throw new IOException($"Choose a new project directory. Already exists: {folder}");
		}
		var templates = new[] { "Starter.csproj", "Plugin.cs", "StarterMod.cs" }.ToDictionary(name => name, name =>
		{
			using var source = Resource(name);
			return source.ReadToEnd().Replace("__MOD_ID__", id, StringComparison.Ordinal);
		});
		var lib = Directory.CreateDirectory(Path.Combine(folder, "lib"));
		var contract = typeof(ICuoMod).Assembly.Location;
		File.Copy(contract, Path.Combine(lib.FullName, Path.GetFileName(contract)));
		foreach (var (file, text) in templates)
		{
			using var output = new StreamWriter(new FileStream(Path.Combine(folder, file), FileMode.CreateNew, FileAccess.Write));
			output.Write(text);
		}
		Console.WriteLine($"Build with dotnet build \"{folder}\". Test bin/Debug/netstandard2.1/{id}.dll with the custody command.");
	}

	internal static void WriteReference(string path)
	{
		using var input = Resource("api");
		using var output = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
		output.WriteLine("# CUO Mod API\n\nGenerated from the public Abstractions contract.\n");
		var types = new System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.List<string>>(StringComparer.Ordinal);
		while (input.ReadLine() is { } line)
		{
			if (line.Length == 0 || line.StartsWith('#'))
			{
				continue;
			}
			var fields = line.Split('|', 5);
			var name = fields[2].Replace("CasualtiesUnknownOnline.Abstractions.", "", StringComparison.Ordinal);
			var owner = fields[0] == "type" ? name : name.Split('.')[0];
			if (!types.TryGetValue(owner, out var members))
			{
				types.Add(owner, members = []);
			}
			var detail = $"`{name} {fields[4]}` ({fields[3]}, {fields[1]})";
			if (fields[0] == "type")
			{
				members.Insert(0, detail);
			}
			else
			{
				members.Add(detail);
			}
		}
		foreach (var (type, members) in types)
		{
			output.WriteLine($"## {type}\n");
			foreach (var entry in members)
			{
				output.WriteLine($"- {entry}");
			}
			output.WriteLine();
		}
	}

	private static StreamReader Resource(string name) => new(typeof(Starter).Assembly.GetManifestResourceStream(name)
		?? throw new InvalidOperationException($"Missing bundled resource {name}. Rebuild ModTool."));
}
