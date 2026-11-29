using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>The native endless Heart carries both players into one new layer and keeps the loop across Continue.</summary>
internal sealed class EndlessHeartCase : AcceptanceCase
{
	public override string Name => "endless-heart";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		try
		{
			await CheckResetAndContinueAsync(context, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await Probe(context, false, "stop-trace", cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task CheckResetAndContinueAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var entered = await Probe(context, false, "enter", cancellationToken).ConfigureAwait(false);
		Require(Flag(entered, "ok"), "the host did not start the native descent to the Heart");
		var before = await ReadPairAsync(context, 9, 0, cancellationToken).ConfigureAwait(false);
		Require(before.All(row => Flag(row, "heart") && !Flag(row, "started")), "both sides must have a fresh Heart");

		var guestArrival = await Probe(context, true, "arrive", cancellationToken).ConfigureAwait(false);
		context.Read("guest reached Heart first", guestArrival);
		Require(Flag(guestArrival, "started") && Flag(guestArrival, "settled")
			&& !Flag(guestArrival, "movementLocked") && Number(guestArrival, "loops") == 0,
			"the guest's arrival locked movement or started a local reset");
		var hostArrival = await Probe(context, false, "arrive", cancellationToken).ConfigureAwait(false);
		context.Read("host reached Heart", hostArrival);
		Require(Flag(hostArrival, "started") && Flag(hostArrival, "movementLocked"), "the host's native cutscene did not start");

		var after = await ReadPairAsync(context, 1, 1, cancellationToken, requireMovement: true).ConfigureAwait(false);
		for (var index = 0; index < after.Length; index++)
		{
			Require(Number(after[index], "body") == Number(before[index], "body")
				&& !Flag(after[index], "heart") && !Flag(after[index], "movementLocked"),
				"the shared reset did not bring the same playable body into the new layer: " + after[index]);
			// The endless branch regenerates around the same body and never implants cargo.
			Require(Flag(after[index], "cargo") == Flag(before[index], "cargo"),
				"the endless reset changed the body's existing cargo: " + after[index]);
		}

		var memberId = context.MemberId;
		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, memberId, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(memberId, cancellationToken).ConfigureAwait(false));
		await ReadPairAsync(context, 1, 1, cancellationToken, requireMovement: true).ConfigureAwait(false);
	}

	private static Task<JsonElement?[]> ReadPairAsync(CaseContext context, int depth, int loops, CancellationToken token, bool requireMovement = false) =>
		Task.WhenAll(ReadSettledAsync(context, false, depth, loops, requireMovement, token), ReadSettledAsync(context, true, depth, loops, requireMovement, token));

	private static async Task<JsonElement?> ReadSettledAsync(CaseContext context, bool member, int depth, int loops, bool requireMovement, CancellationToken token)
	{
		var label = member ? "guest" : "host";
		var budget = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		JsonElement? row;
		do
		{
			row = await Probe(context, member, "read", token).ConfigureAwait(false);
			if (Flag(row, "settled") && Flag(row, "endless") && Number(row, "depth") == depth && Number(row, "loops") == loops
				&& (!requireMovement || !Flag(row, "movementLocked")))
			{
				context.Read($"{label} at depth {depth}, loop {loops}", row);
				return row;
			}
		}
		while (budget.Elapsed < TimeSpan.FromSeconds(40) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

		throw new AssertionException($"{label} did not settle at depth {depth}, loop {loops}, movement required {requireMovement}: {row}");
	}

	private static Task<JsonElement?> Probe(CaseContext context, bool member, string mode, CancellationToken token) =>
		member ? context.MemberRecipeAsync("endless-heart", token, ("mode", mode)) : context.RecipeAsync("endless-heart", token, ("mode", mode));

	private static bool Flag(JsonElement? row, string key) => Value(row, key).ValueKind == JsonValueKind.True;

	private static int Number(JsonElement? row, string key) =>
		Value(row, key) is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : int.MinValue;

	private static JsonElement Value(JsonElement? row, string key) =>
		row is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(key, out var value) ? value : default;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
