using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>One host-created building, both operators, and independent readings of the scene and kernel.</summary>
internal abstract class SharedMachineCase(string prefab) : AcceptanceCase
{
	public override CaseLeftovers Leaves => CaseLeftovers.Hands | CaseLeftovers.Bag | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		context.UseMember(await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
			?? throw new AssertionException("the machine needs a single guest"));
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		try
		{
			await RecordAsync(context, "start", cancellationToken).ConfigureAwait(false);
			await ExerciseAsync(context, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			await RecordAsync(context, "stop", cleanup.Token).ConfigureAwait(false);
		}
	}

	private Task RecordAsync(CaseContext context, string mode, CancellationToken token) => Task.WhenAll(
		context.RecipeAsync("sound-log", token, ("mode", mode), ("match", prefab)),
		context.MemberRecipeAsync("sound-log", token, ("mode", mode), ("match", prefab)));

	protected async Task RejoinAsync(CaseContext context, CancellationToken token)
	{
		var before = await context.Session.ReadCaseWorldAsync(token).ConfigureAwait(false);
		Require(before.RunId != 0 && before.MemberId == context.MemberId, "the original pair left the run");
		await RecordAsync(context, "start", token).ConfigureAwait(false);
		await context.Session.LeaveMemberSessionAndWorldAsync(token).ConfigureAwait(false);
		var remaining = await context.Session.WaitForMemberRemovedAsync(context.MemberId, token).ConfigureAwait(false);
		Require(remaining is { Length: 0 }, "the host did not see the member leave");
		context.Note(await context.Session.EnsureMemberAsync(token).ConfigureAwait(false));
		await context.WaitForMemberBodyAsync(token).ConfigureAwait(false);
		var after = await context.Session.ReadCaseWorldAsync(token).ConfigureAwait(false);
		Require(before.RunId == after.RunId, "the host changed runs during rejoin");
		context.UseMember(after.MemberId ?? throw new AssertionException("missing guest after rejoin"));
		context.Note($"{prefab} in run {after.RunId} rejoined by {context.MemberId}");
	}

	protected abstract Task ExerciseAsync(CaseContext context, CancellationToken token);

	protected sealed record Station(string X, string Y);

	protected async Task<Station> StageAsync(CaseContext context, string offset, CancellationToken token)
	{
		var cleared = await Task.WhenAll(context.RecipeAsync("clear-carried", token, ("slots", "6")),
			context.MemberRecipeAsync("clear-carried", token, ("slots", "6"))).ConfigureAwait(false);
		Require(cleared.All(s => Flag(s, "ok")), "could not clear the operators' hands");
		var staged = await ActionAsync(context, false, new Station(offset, "2"), "stage", "0", false, token).ConfigureAwait(false);
		return new Station(Text(staged, "x"), Text(staged, "y"));
	}

	protected async Task<string> UseAsync(CaseContext context, Station position, bool guest, string amount, CancellationToken token,
		bool bag = false, string mode = "use")
	{
		var result = await ActionAsync(context, guest, position, mode, amount, bag, token).ConfigureAwait(false);
		var id = Text(result, "id");
		Require(id is not ("" or "0"), "the operator did not act on a registered item: " + result);
		return id;
	}

	private async Task<JsonElement?> ActionAsync(CaseContext context, bool guest, Station position, string mode, string amount, bool bag, CancellationToken token)
	{
		(string, string)[] args = [("machine", prefab), ("mode", mode), ("x", position.X), ("y", position.Y), ("amount", amount), ("bag", bag ? "1" : "0")];
		var result = await (guest ? context.MemberRecipeAsync("shared-machine", token, args) : context.RecipeAsync("shared-machine", token, args)).ConfigureAwait(false);
		context.Read($"{(guest ? "guest" : "host")} {mode} {prefab} at {position.X} for {amount}", result);
		Require(Flag(result, "ok"), $"{prefab} {mode} failed: {result}");
		return result;
	}

	protected static async Task<JsonElement[]> BothAsync(CaseContext context, string step, string recipe, (string, string)[] args,
		Func<JsonElement, bool, bool> matches, CancellationToken token)
	{
		var clock = Stopwatch.StartNew();
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		JsonElement?[] pair;
		do
		{
			pair = await Task.WhenAll(context.RecipeAsync(recipe, token, args), context.MemberRecipeAsync(recipe, token, args)).ConfigureAwait(false);
			if (pair.All(s => Flag(s, "ok") && Flag(s, "ready")) && matches(pair[0]!.Value, false) && matches(pair[1]!.Value, true))
			{
				context.Read("host " + step, pair[0]);
				context.Read("guest " + step, pair[1]);
				return [pair[0]!.Value, pair[1]!.Value];
			}
		} while (clock.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
		throw new AssertionException($"{step} did not settle. Host {pair[0]} Guest {pair[1]}");
	}

	protected static string Text(JsonElement? state, string name) => state is { ValueKind: JsonValueKind.Object } row
		&& row.TryGetProperty(name, out var value) ? value.ToString() : "";
	protected static bool Flag(JsonElement? state, string name) => Text(state, name) == bool.TrueString;
	protected static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
