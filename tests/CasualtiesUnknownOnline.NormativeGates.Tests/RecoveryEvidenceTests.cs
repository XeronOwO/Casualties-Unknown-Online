using System;
using System.IO;
using CasualtiesUnknownOnline.AcceptanceSuite;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class RecoveryEvidenceTests
{
	private const string Prefix = "[Error  :Test] [CasualtiesUnknownOnline.Runtime.Persistence.SaveArchiveReader] ";
	private const string First = Prefix + "Live archive of world sample could not be read; trying the unpacked snapshot or the newest backup.";
	private const string Second = Prefix + "World sample opened from backup second.cuoz after a damaged live snapshot.";
	private static readonly LogCounts Clean = new(0, 0, "", "");
	private static readonly LogCounts Damage = new(0, 2, "", First + "\n  at read", Second);

	[Fact]
	public void OnlyTheExpectedDamageAndRecoveryOnTheHostPass()
	{
		var expected = SaveWriteInterruptedCase.RecoveryErrors("sample", "second.cuoz");
		var test = new SaveWriteInterruptedCase();
		Assert.Null(new CaseLogs(Damage, Clean, null).Judge(test, expected));
		Assert.NotNull(new CaseLogs(Damage, Clean, null).Judge(test));
		Assert.NotNull(new CaseLogs(Clean, Damage, null).Judge(test, expected));
		Assert.NotNull(new CaseLogs(Damage, Damage, null).Judge(test, expected));
		Assert.NotNull(new CaseLogs(Damage, Clean, Damage).Judge(test, expected));
		foreach (var host in new[]
		{
			Clean, Damage with { Errors = 1 }, Damage with { Errors = 3 },
			Damage with { SecondError = "" }, Damage with { SecondError = First },
			Damage with { FirstError = Second, SecondError = First },
			Damage with { SecondError = Second.Replace("second.cuoz", "older.cuoz", StringComparison.Ordinal) },
			Damage with { FirstError = First.Replace("sample", "other", StringComparison.Ordinal) },
			Damage with { FirstError = First.Replace("[Error", "[Fatal", StringComparison.Ordinal) },
			Damage with { FirstError = "[Error  :Test] unrelated\n" + First },
		})
		{
			Assert.NotNull(new CaseLogs(host, Clean, null).Judge(test, expected));
		}
	}

	[Fact]
	public void BothArchivePathsComeFromTheCommittedWorldIncludingRebasedPaths()
	{
		var root = Path.GetFullPath("save root; backup tests");
		var committed = Path.Combine(root, "chosen", "backups", "second.cuoz");
		var row = CommittedSave.Parse(root, Line("chosen", "reported.cuoz"), path => path == "reported.cuoz" ? committed : throw new InvalidOperationException());
		Assert.Equal(Path.Combine(root, "chosen", "live.cuoz"), row.Live);
		Assert.Equal(committed, row.Backup);
		Assert.Throws<AssertionException>(() => row.RequireSameWorld(row with { Live = Path.Combine(root, "other", "live.cuoz") }));
		row.RequireSameWorld(row with { Backup = Path.Combine(root, "chosen", "backups", "leave.cuoz") });
	}

	[Theory]
	[InlineData("other", "sample", "backups")]
	[InlineData("sample", "sample", "other")]
	[InlineData("..", "..", "backups")]
	[InlineData(".", ".", "backups")]
	public void RejectMismatchedOrEscapedWorldPaths(string name, string folder, string backupFolder)
	{
		var root = Path.GetFullPath("fixture");
		var backup = Path.Combine(root, folder, backupFolder, "second.cuoz");
		Assert.Throws<AssertionException>(() => CommittedSave.Parse(root, Line(name, backup), Path.GetFullPath));
	}

	private static string Line(string world, string backup) =>
		$"Cut Command committed for world {world}: mid-run cut taken at frame-end, 12 file(s), backup {backup}; 2 characters.";
}
