using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.AcceptanceSuite;
using CasualtiesUnknownOnline.AcceptanceSuite.Cases;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class ClientLogWindowTests
{
	private static readonly Options Endpoints = new() { HostUrl = "host", MemberUrl = "guest", AltUrl = "other" };
	private static readonly LogCounts Clean = new(0, 0, "", "");

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task EachProcessReadsOnlyItsOwnWindow(bool third)
	{
		var seen = new List<string>();
		var window = await ClientLogWindow.MarkAsync(Endpoints, third, (url, _) => Task.FromResult(url switch
		{
			"host" => 11L,
			"guest" => 12L,
			_ => 13L,
		}), CancellationToken.None);
		var result = await window.ReadAsync((url, offset, _) =>
		{
			seen.Add($"{url}/{offset}");
			return Task.FromResult(url == "other" ? new LogCounts(2, 1, "warning", "alt failure") : Clean);
		});
		Assert.Equal(third ? ["host/11", "guest/12", "other/13"] : new[] { "host/11", "guest/12" }, seen);
		if (third)
		{
			Assert.Contains("alt failure", result.Judge(new TwoMemberContainerTransferCase()));
		}
		else
		{
			Assert.Null(result.Alt);
			Assert.Null(result.Judge(new RemoteContainerTransferCase()));
		}
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task MissingThirdReadingFailsWithoutDiscardingThePair(bool failMark)
	{
		var window = await ClientLogWindow.MarkAsync(Endpoints, true, (url, _) =>
			url == "other" && failMark ? throw new IOException("mark") : Task.FromResult(12L), CancellationToken.None);
		var counts = await window.ReadAsync((url, _, _) => url == "other"
			? throw new InvalidOperationException("count") : Task.FromResult(Clean));

		Assert.Equal(Clean, counts.Host);
		Assert.Equal(Clean, counts.Member);
		Assert.Null(counts.Alt);
		Assert.Contains("alt", counts.Judge(new TwoMemberDepartureCase()));
		Assert.Contains(failMark ? "mark" : "count", counts.Problem);
	}

	[Fact]
	public void AnUnrelatedErrorCannotSpendTheRecoveryCasesAllowance()
	{
		var logs = new CaseLogs(Clean, new LogCounts(0, 1, "", "guest exception"), null);
		Assert.NotNull(logs.Judge(new SaveWriteInterruptedCase()));
	}

	[Fact]
	public void AGapOnTheThirdProcessFailsTheSuiteOnlyOnce()
	{
		var pair = new CaseLogs(Clean, Clean, null);
		var triple = new CaseLogs(Clean, Clean, new LogCounts(2, 1, "", "inside"));
		var total = new CaseLogs(Clean, Clean, new LogCounts(3, 2, "", "inside"));
		var summary = SuiteLogs.From(total, [pair, triple]);
		Assert.Equal(1, summary.OutsideErrors);
		Assert.Equal(1, summary.OutsideWarnings);
		Assert.Equal(0, SuiteLogs.From(triple, [pair, triple]).OutsideErrors);
		Assert.Equal("inside", summary.AltTotal!.FirstError);
		Assert.Empty(summary.AltOutside!.FirstError);
		Assert.Equal("inside", SuiteLogs.From(total, [pair]).AltOutside!.FirstError);
		Assert.Null(SuiteLogs.From(pair, [pair]).AltOutside);
	}

	[Theory]
	[InlineData("{}")]
	[InlineData("{\"ok\":false,\"warnings\":0,\"errors\":0}")]
	[InlineData("{\"ok\":true,\"warnings\":1}")]
	[InlineData("{\"ok\":true,\"warnings\":-1,\"errors\":0}")]
	[InlineData("{\"ok\":true,\"warnings\":0,\"errors\":\"0\"}")]
	public void InvalidLogRepliesCannotPassAsClean(string json)
	{
		using var reply = JsonDocument.Parse(json);
		Assert.Throws<InvalidOperationException>(() => SessionDriver.ParseLogCounts(reply.RootElement));
	}
}
