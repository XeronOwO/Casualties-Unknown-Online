using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>A successful native turn removes the same crate from both scenes even when their rigidbodies diverge.</summary>
internal sealed class LockpickCase : AcceptanceCase
{
	public override string Name => "lockpick";
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var path = Path.Combine(RepositoryPaths.Root, "tools", "acceptance", "driver", "eval-declarations", "lockpick-pain-guard.cs");
		var source = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
		foreach (var url in new[] { context.Session.HostUrl, context.Session.MemberUrl })
		{
			Check(await context.Session.ActionAsync(url, "declare", cancellationToken,
				("-Declare", "lockpick-pain-guard"), ("-Text", source)).ConfigureAwait(false));
		}

		var staged = await CrateAsync(context, false, "stage", "0", "", cancellationToken).ConfigureAwait(false);
		var instance = staged.GetProperty("instance").GetRawText();
		var local = await WaitForCrateAsync(context, false, instance, "", 1, cancellationToken).ConfigureAwait(false);
		var key = local.GetProperty("key").GetString()!;
		context.Read("host crate", local);
		var sibling = await WaitForCrateAsync(context, false, staged.GetProperty("sibling").GetRawText(), "", 1, cancellationToken).ConfigureAwait(false);
		var secondKey = sibling.GetProperty("key").GetString()!;
		if (key == secondKey || key[..key.LastIndexOf('/')] != secondKey[..secondKey.LastIndexOf('/')])
		{
			throw new AssertionException($"Expected two distinct creations in the same cell: {key}, {secondKey}");
		}

		context.Read("host sibling", sibling);
		await WaitForCrateAsync(context, true, "0", secondKey, 1, cancellationToken).ConfigureAwait(false);
		var original = await WaitForCrateAsync(context, true, "0", key, 1, cancellationToken).ConfigureAwait(false);
		var replay = Check(await context.MemberRecipeAsync("crate-replay", cancellationToken, ("key", key)).ConfigureAwait(false));
		context.Read("member repeated creation", replay);
		var before = replay.GetProperty("before").GetInt32();
		if (before < 2 || before != replay.GetProperty("after").GetInt32())
		{
			throw new AssertionException("Both crates must stay registered exactly once across snapshot replay.");
		}

		var member = await CrateAsync(context, true, "offset", "0", key, cancellationToken).ConfigureAwait(false);
		context.Read("member displaced crate", member);
		if (member.GetProperty("found").GetInt32() != 1 || member.GetProperty("instance").GetInt32() != original.GetProperty("instance").GetInt32())
		{
			throw new AssertionException("Replaying a creation snapshot replaced or duplicated the original crate.");
		}

		if (Math.Abs(local.GetProperty("x").GetDouble() - member.GetProperty("x").GetDouble()) < 4
			|| member.GetProperty("health").GetDouble() <= 0)
		{
			throw new AssertionException("The second scene needs the same live crate at a distinct position.");
		}

		await OpenAsync(context, false, key, cancellationToken).ConfigureAwait(false);
		foreach (var isMember in new[] { false, true })
		{
			var untouched = await WaitForCrateAsync(context, isMember, "0", secondKey, 1, cancellationToken).ConfigureAwait(false);
			context.Read(isMember ? "member sibling intact" : "host sibling intact", untouched);
			if (untouched.GetProperty("health").GetDouble() != sibling.GetProperty("health").GetDouble())
			{
				throw new AssertionException("Opening one crate changed its sibling's health.");
			}
		}

		context.Read("host displaced sibling", await CrateAsync(context, false, "offset", "0", secondKey, cancellationToken).ConfigureAwait(false));
		await OpenAsync(context, true, secondKey, cancellationToken).ConfigureAwait(false);
	}

	private static async Task OpenAsync(CaseContext context, bool member, string key, CancellationToken cancellationToken)
	{
		var opener = member ? "member" : "host";
		async Task<JsonElement> RunAsync(string recipe, CancellationToken token, params (string, string)[] args) =>
			Check(member ? await context.MemberRecipeAsync(recipe, token, args).ConfigureAwait(false)
				: await context.RecipeAsync(recipe, token, args).ConfigureAwait(false));

		try
		{
			var used = await CrateAsync(context, member, "use", "0", key, cancellationToken).ConfigureAwait(false);
			context.Read($"{opener} native use", used);
			if (!used.GetProperty("picking").GetBoolean() || used.GetProperty("health").GetDouble() <= 0)
			{
				throw new AssertionException("Openable.OnUse did not start the lock on the staged crate.");
			}

			var turn = await RunAsync("lockpick-pain-guard", cancellationToken, ("mode", "start")).ConfigureAwait(false);
			var watch = Stopwatch.StartNew();
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			while (turn.GetProperty("running").GetBoolean() && watch.Elapsed < TimeSpan.FromSeconds(50)
				&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
			{
				turn = await RunAsync("lockpick-pain-guard", cancellationToken, ("mode", "read")).ConfigureAwait(false);
			}

			context.Read($"{opener} native turn", turn);
			if (turn.GetProperty("trace").GetString() != "closed" || turn.GetProperty("progress").GetDouble() != 1
				|| turn.GetProperty("health").GetDouble() != 0)
			{
				throw new AssertionException("Native lock did not complete: " + turn.GetRawText());
			}

			context.Read($"host after {opener} unlock", await WaitForCrateAsync(context, false, "0", key, 0, cancellationToken).ConfigureAwait(false));
			context.Read($"member after {opener} unlock", await WaitForCrateAsync(context, true, "0", key, 0, cancellationToken).ConfigureAwait(false));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await RunAsync("lockpick-pain-guard", cleanup.Token, ("mode", "stop")).ConfigureAwait(false);
			var live = await RunAsync("minigame-live", cleanup.Token).ConfigureAwait(false);
			if (live.GetProperty("kind").GetString() == "LockpingMinigame")
			{
				await RunAsync("minigame-end", cleanup.Token).ConfigureAwait(false);
			}
		}
	}

	private static async Task<JsonElement> WaitForCrateAsync(CaseContext context, bool member, string instance, string key, int count, CancellationToken token)
	{
		var watch = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		JsonElement reading;
		do
		{
			reading = await CrateAsync(context, member, "read", instance, key, token).ConfigureAwait(false);
			if (reading.GetProperty("found").GetInt32() == count)
			{
				return reading;
			}
		}
		while (watch.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		throw new AssertionException($"{(member ? "Member" : "Host")} expected {count} copies: {reading.GetRawText()}");
	}

	private static async Task<JsonElement> CrateAsync(CaseContext context, bool member, string mode, string instance, string key, CancellationToken token)
	{
		(string, string)[] args = [("mode", mode), ("instance", instance), ("key", key)];
		return Check(member ? await context.MemberRecipeAsync("lockpick-crate", token, args).ConfigureAwait(false)
			: await context.RecipeAsync("lockpick-crate", token, args).ConfigureAwait(false));
	}

	private static JsonElement Check(JsonElement? answer) =>
		answer is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
			? value : throw new AssertionException("Lockpick fixture failed: " + (answer?.GetRawText() ?? "no response"));
}
