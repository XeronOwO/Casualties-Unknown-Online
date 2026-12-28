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
	public async Task TwoNormalRestartsLeaveTheCrashTestAvailable()
	{
		using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(8));
		var start = new ProcessStartInfo();
		var calls = new List<int>();
		var server = ManagedHostCrash.ServeAsync(start, calls.Add, () => calls.Add(0), budget.Token, pid => calls.Add(-pid));
		foreach (var pid in new[] { 31, 32 })
		{
			using var client = new ManagedHostCrash(ManagedHostCrash.NameFor(start));
			await client.CloseAsync(pid, budget.Token);
			await client.RestartAsync(budget.Token);
		}
		using var crash = new ManagedHostCrash(ManagedHostCrash.NameFor(start));
		await crash.StopAsync(33, budget.Token);
		await crash.RestartAsync(budget.Token);
		await server;
		Assert.Equal([-31, 0, -32, 0, 33, 0], calls);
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
