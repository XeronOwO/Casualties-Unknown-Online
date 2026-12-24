using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.AcceptanceSuite;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class ManagedHostCrashTests
{
	[Fact]
	public async Task TheLauncherWaitsForTheMemberCheckBeforeReplacingTheHost()
	{
		using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(8));
		var start = new ProcessStartInfo();
		var calls = new List<int>();
		var server = ManagedHostCrash.ServeAsync(start, calls.Add, () => calls.Add(0), budget.Token);
		using var suite = new ManagedHostCrash(ManagedHostCrash.NameFor(start));
		await suite.StopAsync(31, budget.Token);
		Assert.Equal([31], calls);
		await suite.RestartAsync(budget.Token);
		await server;
		Assert.Equal([31, 0], calls);
	}

	[Fact]
	public async Task AnOwnershipRefusalDoesNotLaunchAnotherHost()
	{
		using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(8));
		var start = new ProcessStartInfo();
		var replaced = false;
		var server = ManagedHostCrash.ServeAsync(start,
			_ => throw new InvalidOperationException("wrong endpoint"), () => replaced = true, budget.Token);
		using var suite = new ManagedHostCrash(ManagedHostCrash.NameFor(start));
		var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => suite.StopAsync(31, budget.Token));
		Assert.Contains("wrong endpoint", failure.Message, StringComparison.Ordinal);
		await server;
		Assert.False(replaced);
	}

	[Fact]
	public async Task SuitesWithoutAnIntentionalCrashReleaseTheListener()
	{
		using var budget = new CancellationTokenSource();
		var server = ManagedHostCrash.ServeAsync(new ProcessStartInfo(),
			_ => throw new InvalidOperationException(), () => throw new InvalidOperationException(), budget.Token);
		budget.Cancel();
		await server.WaitAsync(TimeSpan.FromSeconds(5));
	}
}
