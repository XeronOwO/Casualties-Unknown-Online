using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>Check the record itself even on a machine where ignored output still exists.</summary>
[Trait("Category", "NormativeGate")]
public sealed class EvidenceReferenceGateTests
{
	private static readonly Regex LocalOutput = new(
		@"(?<![\w.])\.acceptance(?:[/\\]|\b)|\bacceptance-artifacts-dir\b|\bCUO_FRAME_DIR\b"
		+ @"|(?<![\w.-])artifacts[/\\](?:playtest|release|checks|suite)[/\\](?![\w.-]*<)"
		+ @"|(?<![\w.-])(?:[\w.-]+\.(?:png|jpe?g|webp|mp4|webm|dmp|trx|binlog)|report[/\\]report\.(?:md|json))\b"
		+ @"|(?<![\w.-])(?!(?:latest|Player|LogOutput|CUO)\.log\b)(?!(?:Debug|WorldFingerprintLog|domains)\.(?-i:Log)\b)[\w.-]+\.log\b(?!\s*\()"
		+ @"|\.agent-local[/\\]reviews[/\\]|(?:%TEMP%|%TMP%|\$env:TEMP)[/\\]cuo-[^`\s]+\.(?:txt|md|json)\b"
		+ @"|(?<![\w.-])(?:cuo-(?:red|green|focus|review|format|gates|s\d)|(?:r\d+|ev|probe|capture|dump)-)[\w.-]*\.(?:txt|json|md)\b"
		+ @"|(?<![\w.-])20\d{6}-[\w-]+[/\\][\w.-]+\.(?:md|txt|json|csv|cs|ps1)\b"
		+ @"|^\s*[-*]\s*Artifacts(?:\s*\([^)]*\))?\s*:",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline);

	private static readonly Regex Report = new(
		@"(?<![\w.-])(?:docs[/\\])?evidence[/\\](?<path>(?:acceptance|selfchecks)[/\\][\w./\\-]+\.md)\b",
		RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

	[Fact]
	public void TicketsAndEvidence_DoNotReferReadersToLocalRunOutput()
	{
		var records = Documents().Where(IsRecord).ToArray();
		Assert.True(records.Length >= 600, "Expected both the backlog and the technical evidence.");
		var findings = new List<string>();
		foreach (var path in records)
		{
			var text = RepositoryPaths.ReadText(path);
			var match = LocalOutput.Match(text);
			if (match.Success)
			{
				findings.Add($"{path}({text[..match.Index].Count(c => c == '\n') + 1}): {match.Value.Trim()}");
			}
		}

		Assert.True(findings.Count == 0,
			$"{findings.Count} records refer to local output. Record observations and repeat steps.\n"
			+ string.Join("\n", findings.Take(12)));
	}

	[Fact]
	public void InlineReportPaths_NameExistingRepositoryDocuments()
	{
		var documents = Documents().ToHashSet(StringComparer.Ordinal);
		var failures = new List<string>();
		var checkedPaths = 0;
		foreach (var path in documents)
		{
			foreach (Match match in Report.Matches(RepositoryPaths.ReadText(path)))
			{
				var target = "docs/evidence/" + match.Groups["path"].Value.Replace('\\', '/');
				checkedPaths++;
				if (!documents.Contains(target))
				{
					failures.Add($"{path}: {target}");
				}
			}
		}

		Assert.True(checkedPaths >= 100, "The scan must reach inline references in historical records.");
		Assert.True(failures.Count == 0, string.Join("\n", failures));
	}

	[Theory]
	[InlineData("See `.acceptance/old/report.json`")]
	[InlineData(@"See ..\.acceptance\run\frame")]
	[InlineData("under acceptance-artifacts-dir")]
	[InlineData("Artifacts on disk\n- Artifacts: batch-id")]
	[InlineData("| pass | view-2.PNG |")]
	[InlineData("see red-run.log")]
	[InlineData("see output.LOG")]
	[InlineData("artifacts/playtest/old/result.zip")]
	[InlineData("report/report.md")]
	[InlineData(@"%TEMP%\cuo-review-stage.md")]
	[InlineData("r2-body-body.json")]
	[InlineData("ev-load.txt")]
	[InlineData(".agent-local/reviews/prior-review.md")]
	[InlineData("cuo-focus2-sample.txt")]
	public void LocalEvidenceIsDetected(string text)
	{
		Assert.Matches(LocalOutput, text);
	}

	[Theory]
	[InlineData("src/CasualtiesUnknownOnline.Acceptance/Driver.cs")]
	[InlineData("`Debug.Log` and domains.Log.LogInformation(...) and WorldFingerprintLog.Log")]
	[InlineData("The host logged zero warnings in LogOutput.log.")]
	[InlineData("Run A measured 12 ms. Compare with run B at 19 ms.")]
	[InlineData("The tool writes the candidate under artifacts/api-surface/.")]
	[InlineData("Deployed artifact: 0.1.0+abcdef987")]
	public void SourcePathsAndObservationsAreAllowed(string text)
	{
		Assert.DoesNotMatch(LocalOutput, text);
	}

	[Fact]
	public void IncludesLessonsAndHistoricalRecordsAndRecognizesInlinePaths()
	{
		Assert.True(IsRecord("docs/backlog/done/closed.md"));
		Assert.True(IsRecord("docs/evidence/selfchecks/world/example.md"));
		Assert.True(IsRecord("docs/acceptance/lessons.md"));
		Assert.False(IsRecord("docs/acceptance/workflow.md"));
		Assert.Equal("acceptance/a.md", Report.Match("docs/evidence/acceptance/a.md#case").Groups["path"].Value);
		Assert.DoesNotMatch(Report, "docs/acceptance/workflow.md");
		Assert.Matches(LocalOutput, "20261002-p/p-review-report.md");
	}

	private static bool IsRecord(string path) =>
		path == "docs/acceptance/lessons.md"
		|| path.StartsWith("docs/backlog/", StringComparison.Ordinal)
		|| path.StartsWith("docs/evidence/", StringComparison.Ordinal);

	private static IEnumerable<string> Documents() =>
		File.ReadLines(RepositoryPaths.File("docs/standard/document-census.txt"))
			.Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('#'))
			.Select(line => line.Split('|')[0].Trim());
}
