using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Check both an existing proxy and a new one built from a burning flare after Continue.</summary>
internal sealed class FlareCase(bool restore = false) : AcceptanceCase
{
	public override string Name => restore ? "flare-continue" : "flare";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.ClearBodyAsync(cancellationToken);
		if (restore)
		{
			var given = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken, ("-Text", "/give @s flare{Condition:0.6f}"));
			context.Read("host grants a partly spent flare", given);
		}
		else
		{
			var provided = await context.RecipeAsync("item-provide", cancellationToken, ("type", "flare"), ("mode", "create"));
			context.Read("host staged flare", provided);
			if (provided is not { } item || !item.GetProperty("ok").GetBoolean())
			{
				throw new AssertionException("Could not provide the native flare.");
			}
		}

		var initial = await ReadPairAsync("before use", false);
		if (restore && Math.Abs(initial[0].GetProperty("condition").GetDouble() - 0.6) > 0.001)
		{
			throw new AssertionException("The granted flare did not start at 60% condition.");
		}

		var used = await context.RecipeAsync("item-use", cancellationToken, ("type", "flare"), ("aim-x", "0"), ("aim-y", "0"));
		context.Read("host uses carried flare", used);
		if (used is not { } action || !action.GetProperty("ok").GetBoolean() || !action.GetProperty("heldAfter").GetBoolean())
		{
			throw new AssertionException("The native use action did not leave a carried flare.");
		}

		var lit = await ReadPairAsync("after use", true);
		for (var i = 0; i < lit.Length; i++)
		{
			if (initial[i].GetProperty("instance").GetInt32() != lit[i].GetProperty("instance").GetInt32()
				|| initial[i].GetProperty("id").GetString() != lit[i].GetProperty("id").GetString())
			{
				throw new AssertionException("The flare was replaced during activation.");
			}
		}

		if (restore)
		{
			var before = await GuestCloneCountAsync();
			// Leaving writes the archive that Continue actually reads, superseding any earlier /save.
			context.Note(await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken));
			await context.Session.LeaveMemberSessionAndWorldAsync(cancellationToken);
			var atMenu = await GuestCloneCountAsync();
			context.Note($"Remote bodies created on guest before leaving and at menu: {before}, {atMenu}");
			var stored = await SaveContinueCycle.ReadStoredAsync(context, cancellationToken);
			var id = lit[0].GetProperty("id").GetString();
			var matches = stored.GetProperty("items").EnumerateArray().Where(row => row.GetProperty("instanceId").GetString() == id).ToArray();
			if (matches.Length != 1 || matches[0].GetProperty("id").GetString() != "flare")
			{
				throw new AssertionException($"Expected one carried flare with id {id} in the archive. Got {stored}");
			}

			context.Read("archived flare", matches[0]);
			var remaining = matches[0].GetProperty("condition").GetDouble();
			if (Math.Abs(remaining - lit[0].GetProperty("condition").GetDouble()) > 0.02)
			{
				throw new AssertionException("The stored flare lost its remaining condition.");
			}

			context.Note(await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken));
			await context.WaitForHostBodyAsync(cancellationToken);
			context.Note(await context.Session.EnsureMemberAsync(cancellationToken));
			await context.WaitForMemberBodyAsync(cancellationToken);
			var reloaded = await ReadPairAsync("after Continue", true);
			for (var i = 0; i < reloaded.Length; i++)
			{
				if (reloaded[i].GetProperty("id").GetString() != id
					|| reloaded[i].GetProperty("instance").GetInt32() == lit[i].GetProperty("instance").GetInt32()
					|| Math.Abs(reloaded[i].GetProperty("condition").GetDouble() - remaining) > 0.02)
				{
					throw new AssertionException($"Continue did not recreate the same burning flare. Stored {matches[0]}, restored {reloaded[i]}");
				}
			}

			if (atMenu != before)
			{
				throw new AssertionException("The guest recreated a remote body with its carried flare during menu return.");
			}
		}

		async Task<int> GuestCloneCountAsync()
		{
			var log = await context.MemberLogTailAsync("Remote body for ", 1, cancellationToken);
			return log is { } row && row.TryGetProperty("count", out var value) && int.TryParse(value.GetString(), out var count) && count > 0
				? count : throw new AssertionException("Could not read the guest's remote body creation log: " + log);
		}

		async Task<JsonElement[]> ReadPairAsync(string stage, bool activated)
		{
			var timer = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			JsonElement?[] pair;
			do
			{
				pair = await Task.WhenAll(context.RecipeAsync("flare-state", cancellationToken, ("side", "owner")),
					context.MemberRecipeAsync("flare-state", cancellationToken, ("side", "proxy")));
				if (pair[0] is { } owner && pair[1] is { } proxy && Ready(owner, activated) && Ready(proxy, activated)
					&& owner.GetProperty("id").GetString() == proxy.GetProperty("id").GetString()
					&& Math.Abs(owner.GetProperty("condition").GetDouble() - proxy.GetProperty("condition").GetDouble()) < 0.02)
				{
					context.Read("host flare " + stage, owner);
					context.Read("member flare " + stage, proxy);
					return [owner, proxy];
				}
			}
			while (timer.Elapsed < TimeSpan.FromSeconds(7) && await tick.WaitForNextTickAsync(cancellationToken));
			throw new AssertionException($"Flare {stage} did not converge. Host {pair[0]}, member {pair[1]}");
		}
	}

	private static bool Ready(JsonElement result, bool active) => result.GetProperty("ok").GetBoolean()
		&& result.GetProperty("id").GetString() is not (null or "" or "0")
		&& result.GetProperty("activated").GetBoolean() == active && result.GetProperty("open").GetBoolean() == active
		&& result.GetProperty("lit").GetBoolean() == active && result.GetProperty("decay").GetDouble() == (active ? 1 : 0)
		&& result.GetProperty("condition").GetDouble() > 0;
}
