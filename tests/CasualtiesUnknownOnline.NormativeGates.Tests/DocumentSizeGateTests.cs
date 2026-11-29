using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// A document is sized for a reader: 400 lines is the ceiling, and a page over it is keeping what happened instead of what
/// a reader needs. The pages already over the ceiling are listed with their recorded size in
/// <c>docs/standard/document-size-baseline.txt</c>, and this gate only lets that list shrink — a page that comes under the
/// ceiling has to leave the list, nothing may join it, and no page may grow past its own row. The rule is
/// <c>docs/AGENTS.md</c> §6 (user ruling, 2026-11-29: a document so long its own writer will not read it is meaningless).
/// </summary>
public class DocumentSizeGateTests
{
	/// <summary>The ceiling a page is sized for, and the one the baseline rows exist to shrink toward.</summary>
	private const int Ceiling = 400;

	private const string BaselinePath = "docs/standard/document-size-baseline.txt";

	/// <summary>Directories whose markdown is input to something else rather than a page of the document system.</summary>
	private static readonly string[] Skipped = [".git", ".acceptance", ".agent-local", "artifacts", "bin", "obj", "node_modules", "reversing"];

	[Fact]
	public void EveryDocument_StaysInsideItsCeilingAndTheBaselineOnlyShrinks()
	{
		var baseline = Baseline();
		var failures = new List<string>();
		foreach (var (path, lines) in Documents())
		{
			if (!baseline.TryGetValue(path, out var allowed))
			{
				if (lines > Ceiling)
				{
					failures.Add($"{path} is {lines} lines, over the {Ceiling}-line ceiling, and {BaselinePath} does not name it: clean it up or delete it");
				}

				continue;
			}

			if (lines > allowed)
			{
				failures.Add($"{path} grew from {allowed} to {lines} lines, past its own recorded size: reorganise it instead of appending");
			}

			if (lines <= Ceiling)
			{
				failures.Add($"{path} is {lines} lines, inside the {Ceiling}-line ceiling, so its row in {BaselinePath} has done its job: delete the row");
			}
		}

		foreach (var path in baseline.Keys)
		{
			if (!File.Exists(RepositoryPaths.File(path)))
			{
				failures.Add($"{BaselinePath} names {path}, which does not exist: delete the row");
			}
		}

		Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
	}

	private static IEnumerable<(string Path, int Lines)> Documents()
	{
		var root = RepositoryPaths.Root;
		var prefix = root.Replace('\\', '/').TrimEnd('/') + "/";
		foreach (var file in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories))
		{
			var path = file.Replace('\\', '/');
			if (!path.StartsWith(prefix, StringComparison.Ordinal))
			{
				continue;
			}

			var relative = path.Substring(prefix.Length);
			if (Skipped.Any(directory => ("/" + relative).Contains("/" + directory + "/", StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}

			yield return (relative, File.ReadAllLines(file).Length);
		}
	}

	private static Dictionary<string, int> Baseline()
	{
		var rows = new Dictionary<string, int>(StringComparer.Ordinal);
		var file = RepositoryPaths.File(BaselinePath);
		if (!File.Exists(file))
		{
			return rows;
		}

		foreach (var line in File.ReadAllLines(file))
		{
			var trimmed = line.Trim();
			if (trimmed.Length == 0 || trimmed.StartsWith('#'))
			{
				continue;
			}

			var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length >= 2 && int.TryParse(parts[parts.Length - 1], out var size))
			{
				rows[parts[0]] = size;
			}
		}

		return rows;
	}
}
