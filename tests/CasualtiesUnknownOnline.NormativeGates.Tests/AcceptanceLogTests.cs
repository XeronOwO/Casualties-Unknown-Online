using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.AcceptanceSuite;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class AcceptanceLogTests
{
	[Fact]
	public async Task CasesShareConnectionsUntilTheCorrespondingGameRestarts()
	{
		var options = new Options();
		await using var connections = new DriverConnections(options.DriverEvalTimeoutMs);
		var setup = new SessionDriver(options, connections);
		var next = new SessionDriver(options, connections);
		var host = setup.ClientFor(options.HostUrl);
		var member = setup.ClientFor(options.MemberUrl);
		Assert.NotSame(host, member);
		Assert.Same(host, next.ClientFor(options.HostUrl));
		Assert.Same(member, next.ClientFor(options.MemberUrl));

		await connections.ForgetAsync(options.HostUrl);
		Assert.NotSame(host, next.ClientFor(options.HostUrl));
		Assert.Same(setup.ClientFor(options.HostUrl), next.ClientFor(options.HostUrl));
		Assert.Same(member, next.ClientFor(options.MemberUrl));
	}

	[Fact]
	public async Task ConcurrentClientReadingsKeepTheirValuesAndTimelineOrder()
	{
		var path = Path.GetTempFileName();
		try
		{
			var options = new Options();
			using var timeline = new Timeline(path);
			await using var connections = new DriverConnections(options.DriverEvalTimeoutMs);
			var context = new CaseContext(options, Path.GetTempPath(), new SessionDriver(options, connections), timeline);
			const int count = 128;
			Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, index =>
			{
				context.Read($"probe {index}", JsonSerializer.SerializeToElement(index));
				context.Note($"done {index}");
			});

			Assert.Equal(count, context.Readings.Count);
			Assert.Equal(2 * count, context.Notes.Count);
			Assert.Equal(context.Notes.Count, timeline.Lines.Count);
			for (var i = 0; i < count; i++)
			{
				Assert.Equal($"{i}", context.Readings[$"probe {i}"]);
				Assert.Contains($"probe {i} = {i}", context.Notes);
				Assert.Contains($"done {i}", context.Notes);
			}

			for (var i = 0; i < context.Notes.Count; i++)
			{
				Assert.EndsWith(" " + context.Notes[i], timeline.Lines[i]);
			}
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public async Task WaitsForACompleteNewLineAfterTheByteMark()
	{
		var path = Path.GetTempFileName();
		using var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(5));
		try
		{
			File.WriteAllText(path, "\u5f00\u59cb: saved previous world\r\n\u5f00\u59cb: ");
			var mark = AcceptanceLog.Mark(path);
			var waiting = AcceptanceLog.WaitAsync(path, mark, "saved", TimeSpan.FromSeconds(30), watchdog.Token);

			File.AppendAllText(path, "saved previous operation\r\nsaved");
			Assert.Null(AcceptanceLog.Find(path, mark, "saved"));
			File.AppendAllText(path, " current world\r\n");

			Assert.Equal("saved current world", await waiting);
			Assert.Equal(1, AcceptanceLog.Count(path, mark, "saved"));
			File.AppendAllText(path, "saved again\nsaved incomplete");
			Assert.Equal(2, AcceptanceLog.Count(path, mark, "saved"));
		}
		finally
		{
			watchdog.Cancel();
			File.Delete(path);
		}
	}

	[Fact]
	public async Task FindsAnAppendThatLandedBeforeWaiting()
	{
		var path = Path.GetTempFileName();
		try
		{
			var mark = AcceptanceLog.Mark(path);
			File.AppendAllText(path, "restored this world\n");

			Assert.Equal("restored this world", await AcceptanceLog.WaitAsync(
				path, mark, "restored", TimeSpan.FromSeconds(5), CancellationToken.None));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public async Task ReadsAFlushedLineWhileTheWriterStaysOpen()
	{
		var path = Path.GetTempFileName();
		try
		{
			using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
			using var writer = new StreamWriter(stream);
			var waiting = AcceptanceLog.WaitAsync(path, 0, "saved", TimeSpan.FromSeconds(30), CancellationToken.None);

			await writer.WriteLineAsync("saved while the writer is open");
			await writer.FlushAsync();

			Assert.Equal("saved while the writer is open", await waiting.WaitAsync(TimeSpan.FromSeconds(3)));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public async Task PropagatesCancellationWithoutWaitingForTheLogBudget()
	{
		var path = Path.GetTempFileName();
		try
		{
			using var deadline = new CancellationTokenSource();
			var waiting = AcceptanceLog.WaitAsync(path, 0, "saved", TimeSpan.FromSeconds(30), deadline.Token);
			deadline.Cancel();

			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(5)));
		}
		finally
		{
			File.Delete(path);
		}
	}
}
