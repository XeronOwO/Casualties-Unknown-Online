using System.Diagnostics;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Two guests descend with the host. After both leave, the next screen belongs to the host alone.</summary>
internal sealed class LoadingPartyCase : TwoMemberCase
{
	public override string Name => "two-member-loading-party";
	public override bool LeavesTheRunChanged => true;
	public override CaseCost Cost => CaseCost.NewWorld;

	protected override async Task RunWithSecondMemberAsync(CaseContext context, CancellationToken token)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		JsonElement? entry = null;
		context.Note(await session.EnsureSecondMemberAsync(token, async () =>
		{
			if (entry != null)
			{
				return;
			}
			var sample = await fixture.ReadAsync(session.AltUrl, "loading-party", token);
			if (sample.GetProperty("depth").GetInt32() >= 0 && sample.GetProperty("visible").GetBoolean()
				&& sample.GetProperty("seats").GetInt32() == 3 && sample.GetProperty("distinct").GetInt32() == 3
				&& !sample.GetProperty("interactive").GetBoolean() && !sample.GetProperty("native").GetBoolean())
			{
				entry = sample;
			}
		}));
		context.Read("late arrival", entry ?? throw new AssertionException("the arriving player did not see all three seats"));
		var all = new[] { host, session.MemberUrl, session.AltUrl };
		await Task.WhenAll(all.Select(url => session.CloseWindowAsync(url, token)));
		await CheckDescentAsync(all);
		await session.ClearMemberSessionAsync(token, session.AltUrl);
		await session.ClearMemberSessionAsync(token);
		await CheckDescentAsync([host]);

		async Task CheckDescentAsync(string[] viewers)
		{
			var start = await fixture.ReadAsync(host, "loading-party", token);
			var depth = start.GetProperty("depth").GetInt32() + 1;
			Require(depth > 0, "the host has no world");
			await fixture.ReadAsync(host, "native-console-route", token, ("line", "skiplayer"));
			var observations = await Task.WhenAll(viewers.Select(ReadTransitionAsync));
			for (var i = 0; i < viewers.Length; i++)
			{
				context.Read($"layer {depth + 1} view {i + 1}", observations[i]);
			}

			async Task<JsonElement> ReadTransitionAsync(string url)
			{
				using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
				var clock = Stopwatch.StartNew();
				JsonElement? seen = null;
				JsonElement state;
				do
				{
					state = await fixture.ReadAsync(url, "loading-party", token);
					if (state.GetProperty("depth").GetInt32() != depth)
					{
						continue;
					}

					var seats = state.GetProperty("seats").GetInt32();
					var native = state.GetProperty("native").GetBoolean();
					if (state.GetProperty("visible").GetBoolean())
					{
						if (state.GetProperty("line").GetBoolean() && !state.GetProperty("moving").GetBoolean()
							&& !state.GetProperty("interactive").GetBoolean() && native == (viewers.Length == 1)
							&& seats == (native ? 0 : viewers.Length) && seats == state.GetProperty("distinct").GetInt32())
						{
							seen = state;
						}
					}
					else if (!state.GetProperty("active").GetBoolean() && seats == 0 && native)
					{
						return seen ?? throw new AssertionException("no visible group before hand-back " + state);
					}
				}
				while (clock.Elapsed < TimeSpan.FromSeconds(55) && await timer.WaitForNextTickAsync(token));
				throw new AssertionException("loading did not finish with the original image restored " + state);
			}
		}
	}
}
