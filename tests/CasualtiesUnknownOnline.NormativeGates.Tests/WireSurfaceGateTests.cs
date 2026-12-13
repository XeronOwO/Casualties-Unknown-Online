using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>The snapshot must describe exactly the current declarations, independently of the version policy.</summary>
public class WireSurfaceGateTests
{
	[Fact]
	public void TheWireSurface_MatchesTheRecordedBaseline()
	{
		var scan = WireSurfaceGate.ScanTree();
		if (File.Exists(RepositoryPaths.File(WireSurfaceGate.BaselinePath))
			&& WireSurfaceGate.Matches(scan, RepositoryPaths.ReadText(WireSurfaceGate.BaselinePath)))
		{
			return;
		}

		WireSurfaceGate.EmitForReview(scan);
		Assert.Fail($"Review the current wire snapshot at {WireSurfaceGate.CandidatePath} and replace {WireSurfaceGate.BaselinePath}.");
	}

	[Fact]
	public void TheBaselineAndTheScan_MeetTheCensusFloor()
	{
		var scan = WireSurfaceGate.ScanTree();
		var lines = scan.Lines;
		var recorded = RepositoryPaths.ReadText(WireSurfaceGate.BaselinePath).Split('\n');

		var messages = lines.Count(line => line.StartsWith("msg|", StringComparison.Ordinal));
		var members = lines.Count(line => line.StartsWith("member|", StringComparison.Ordinal));
		var ids = lines.Count(line => line.StartsWith("id|", StringComparison.Ordinal));
		var enums = lines.Count(line => line.StartsWith("enum|", StringComparison.Ordinal));

		var failures = new List<string>();
		if (scan.FileCount < WireSurfaceGate.MinimumFiles)
		{
			failures.Add($"the scan read {scan.FileCount} declared files (floor {WireSurfaceGate.MinimumFiles})");
		}

		if (messages < WireSurfaceGate.MinimumMessageTypes)
		{
			failures.Add($"the scan derived {messages} message types (floor {WireSurfaceGate.MinimumMessageTypes})");
		}

		if (members < WireSurfaceGate.MinimumMemberLines)
		{
			failures.Add($"the scan derived {members} member lines (floor {WireSurfaceGate.MinimumMemberLines})");
		}

		if (ids < WireSurfaceGate.MinimumIdLines)
		{
			failures.Add($"the scan derived {ids} message ids (floor {WireSurfaceGate.MinimumIdLines})");
		}

		if (enums < WireSurfaceGate.MinimumEnums)
		{
			failures.Add($"the scan derived {enums} enum value lines (floor {WireSurfaceGate.MinimumEnums})");
		}

		var recordedMembers = recorded.Count(line => line.StartsWith("member|", StringComparison.Ordinal));
		if (recordedMembers < WireSurfaceGate.MinimumMemberLines)
		{
			failures.Add($"the baseline records {recordedMembers} member lines (floor {WireSurfaceGate.MinimumMemberLines})");
		}

		Assert.True(failures.Count == 0, "wire-surface census floor failed: " + string.Join("; ", failures));
	}

	[Fact]
	public void TheMatcher_AcceptsOnlyTheCanonicalSnapshotAcrossLineEndings()
	{
		var scan = new WireSurfaceScan { FileCount = 1, Lines = ["id|Ping=1", "msg|PingMsg"] };
		var snapshot = WireSurfaceGate.Render(scan);

		Assert.True(WireSurfaceGate.Matches(scan, snapshot.ReplaceLineEndings("\n")));
		Assert.True(WireSurfaceGate.Matches(scan, snapshot.ReplaceLineEndings("\r\n")));
		Assert.False(WireSurfaceGate.Matches(scan, snapshot + scan.Lines[1] + Environment.NewLine));
		Assert.False(WireSurfaceGate.Matches(scan, snapshot + "# historical note" + Environment.NewLine));
	}

	[Theory]
	[InlineData("id|Ping=1", "id|Ping=2")]
	[InlineData("member|PingMsg|1|int64|single", "member|PingMsg|1|int32|single")]
	[InlineData("member|PingMsg|1|int64|single", "member|PingMsg|2|int64|single")]
	[InlineData("enum|PingKind|Tick=0", "enum|PingKind|Tick=1")]
	public void TheMatcher_RequiresExactlyTheCurrentDeclarations(string first, string second)
	{
		var scan = new WireSurfaceScan { FileCount = 1, Lines = [first, "msg|PingMsg"] };
		var snapshot = WireSurfaceGate.Render(scan);
		var extended = new WireSurfaceScan { FileCount = 1, Lines = [first, "msg|PingMsg", "msg|PongMsg"] };
		var changed = new WireSurfaceScan { FileCount = 1, Lines = [second, "msg|PingMsg"] };

		Assert.True(WireSurfaceGate.Matches(scan, snapshot));
		Assert.False(WireSurfaceGate.Matches(extended, snapshot));
		Assert.False(WireSurfaceGate.Matches(scan, WireSurfaceGate.Render(extended)));
		Assert.False(WireSurfaceGate.Matches(changed, snapshot));
	}

	[Fact]
	public void TheDerivation_ReadsTheWireAttributesAndNothingElse()
	{
		const string source = """
			using ProtoBuf;

			namespace X;

			[ProtoContract]
			public sealed class WireMsg
			{
				[ProtoMember(2)]
				public int Count { get; set; }

				[ProtoMember(1, DataFormat = DataFormat.FixedSize)]
				public float Ratio { get; set; }

				public string Note { get; set; } = "";
			}

			public sealed class NotOnTheWire
			{
				[ProtoMember(9)]
				public int Ignored { get; set; }
			}

			public enum WireKind
			{
				First = 4,
				Second,
			}
			""";

		var lines = WireSurfaceGate.DeriveFromSource(source);

		Assert.Contains("msg|WireMsg", lines);
		Assert.Contains("member|WireMsg|1|float|single|fixed", lines);
		Assert.Contains("member|WireMsg|2|int32|single", lines);
		Assert.Contains("enum|WireKind|First=4", lines);
		Assert.Contains("enum|WireKind|Second=5", lines);
		Assert.DoesNotContain(lines, line => line.Contains("Ignored", StringComparison.Ordinal));
		Assert.DoesNotContain(lines, line => line.Contains("Note", StringComparison.Ordinal));
		Assert.DoesNotContain(lines, line => line.Contains("NotOnTheWire", StringComparison.Ordinal));
	}
}
