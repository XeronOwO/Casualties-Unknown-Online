using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// Active work needs a run sheet. Older tickets without a sheet keep their original record.
/// Check the shape of the sheet and the status of its steps. Only comparing the original request
/// with the implementation can establish whether the steps cover the work.
/// </summary>
[Trait("Category", "NormativeGate")]
public sealed class BacklogRunSheetGateTests
{
	private const string SheetHeading = "## Run sheet";

	[Fact]
	public void EveryTicketClosedUnderADoneStatus_HasNoOpenStepLeft()
	{
		var violations = new List<string>();
		foreach (var (path, text) in ReadTickets())
		{
			var lines = text.Split('\n').Select(line => line.Trim()).ToArray();
			var heading = Array.IndexOf(lines, SheetHeading);
			if (heading < 0)
			{
				if (path.StartsWith("docs/backlog/in-progress/", StringComparison.Ordinal))
				{
					violations.Add($"{path}: active work needs a run sheet");
				}
				continue;
			}

			if (!HasStep(lines.Skip(heading + 1)))
			{
				violations.Add($"{path}: declares a run sheet but carries no checkbox step");
			}

			var closed = path.StartsWith("docs/backlog/done/", StringComparison.Ordinal)
				|| text.Contains("- Status: Done", StringComparison.Ordinal);
			if (!closed)
			{
				continue;
			}

			var open = lines.Count(line => line.StartsWith("- [ ]", StringComparison.Ordinal));
			if (open > 0)
			{
				violations.Add($"{path}: closed while {open} run-sheet step(s) are still open");
			}
		}

		Assert.True(violations.Count == 0,
			"run sheets disagree with their tickets' closure:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
	}

	[Fact]
	public void LinksAndStepsOutsideTheSheetCannotStandInForThePlannedWork()
	{
		Assert.False(HasStep(["- [source](file.md)", "## Results", "- [x] checked later"]));
		Assert.True(HasStep(["- [ ] check both players"]));
		Assert.True(HasStep(["- [x] checked both players"]));
	}

	private static bool HasStep(IEnumerable<string> lines) =>
		lines.TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
			.Any(line => line.StartsWith("- [ ] ", StringComparison.Ordinal)
				|| line.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase));

	private static IEnumerable<(string Path, string Text)> ReadTickets()
	{
		var root = FindRepositoryRoot();
		foreach (var folder in new[] { "todo", "in-progress", "review", "done" })
		{
			var directory = Path.Combine(root, "docs", "backlog", folder);
			if (!Directory.Exists(directory))
			{
				continue;
			}

			foreach (var file in Directory.EnumerateFiles(directory, "*.md").OrderBy(f => f, StringComparer.Ordinal))
			{
				yield return ($"docs/backlog/{folder}/{Path.GetFileName(file)}", File.ReadAllText(file));
			}
		}
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			if (Directory.Exists(Path.Combine(directory.FullName, "docs", "backlog")))
			{
				return directory.FullName;
			}

			directory = directory.Parent;
		}

		throw new InvalidOperationException("repository root (docs/backlog) not found above " + AppContext.BaseDirectory);
	}
}
