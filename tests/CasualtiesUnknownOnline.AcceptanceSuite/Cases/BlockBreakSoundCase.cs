using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>A native rock break reaches the other client's terrain and audio in both directions.</summary>
internal sealed class BlockBreakSoundCase : AcceptanceCase
{
	private const int Rock = 1;

	public override string Name => "block-break-sound";
	public override bool NeedsDiggableGround => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		await CheckBreakAsync(context, memberBreaks: false, cancellationToken).ConfigureAwait(false);
		await CheckBreakAsync(context, memberBreaks: true, cancellationToken).ConfigureAwait(false);
	}

	private static async Task CheckBreakAsync(CaseContext context, bool memberBreaks, CancellationToken token)
	{
		var direction = memberBreaks ? "member to host" : "host to member";
		Task<JsonElement?> Breaker(string recipe, params (string, string)[] args) => memberBreaks
			? context.MemberRecipeAsync(recipe, token, args) : context.RecipeAsync(recipe, token, args);
		Task<JsonElement?> Receiver(string recipe, params (string, string)[] args) => memberBreaks
			? context.RecipeAsync(recipe, token, args) : context.MemberRecipeAsync(recipe, token, args);

		var offsets = new (int X, int Y)[] { (0, -1), (1, 0), (-1, 0), (0, 1), (1, -1), (-1, -1), (2, 1), (-2, 1), (0, 2) };
		(int X, int Y)? empty = null;
		(int X, int Y)? target = null;
		foreach (var (x, y) in offsets)
		{
			var cell = await Breaker("block-read", ("dx", Format(x)), ("dy", Format(y))).ConfigureAwait(false);
			if (!Flag(cell, "ok") || Number(cell, "cellX") is not { } cellX || Number(cell, "cellY") is not { } cellY)
			{
				continue;
			}

			if (Number(cell, "block") == Rock)
			{
				target = (cellX, cellY);
				break;
			}

			if (Number(cell, "block") == 0)
			{
				empty ??= (cellX, cellY);
			}
		}

		if (target is null && empty is { } air)
		{
			var placed = await Breaker("block-set-at", ("x", Format(air.X)), ("y", Format(air.Y)), ("block", Format(Rock))).ConfigureAwait(false);
			context.Read(direction + " staged rock", placed);
			Require(Flag(placed, "ok") && Number(placed, "blockAfter") == Rock, "rock placement failed: " + placed);
			target = air;
		}

		Require(target is not null, "no standing rock or empty cell was found for " + direction);
		(string, string)[] cellArgs = [("x", Format(target!.Value.X)), ("y", Format(target.Value.Y))];
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(125));
		var budget = Stopwatch.StartNew();
		JsonElement? before;
		do
		{
			before = await Receiver("block-read-at", cellArgs).ConfigureAwait(false);
		}
		while (!Holds(before, Rock) && budget.Elapsed < TimeSpan.FromSeconds(8)
			&& await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

		context.Read(direction + " receiver before", before);
		Require(Holds(before, Rock), "the receiver never held rock at the shared cell: " + before);

		var armed = await Receiver("sound-log", ("mode", "start"), ("match", "rock")).ConfigureAwait(false);
		Require(Flag(armed, "ok"), "the receiver could not arm the sound recorder: " + armed);

		try
		{
			var hit = await Breaker("block-break-at", [.. cellArgs, ("dmg", "5000")]).ConfigureAwait(false);
			context.Read(direction + " native hit", hit);
			Require(Flag(hit, "ok") && Number(hit, "blockBefore") == Rock && Number(hit, "blockAfter") == 0,
				"the native damage roll did not remove the staged rock: " + hit);

			budget.Restart();
			JsonElement? after;
			JsonElement? audio;
			do
			{
				after = await Receiver("block-read-at", cellArgs).ConfigureAwait(false);
				audio = await Receiver("block-break-audio-at", cellArgs).ConfigureAwait(false);
			}
			while ((!Holds(after, 0) || !Heard(audio)) && budget.Elapsed < TimeSpan.FromSeconds(8)
				&& await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

			context.Read(direction + " receiver after", after);
			context.Read(direction + " rock sounds at the cell", audio);
			Require(Holds(after, 0), "the shared cell remained solid on the receiver: " + after);
			Require(Heard(audio), "the receiver did not play a rock clip at the broken cell: " + audio);
		}
		finally
		{
			await Receiver("sound-log", ("mode", "stop"), ("match", "rock")).ConfigureAwait(false);
		}

		bool Holds(JsonElement? row, int block) => Flag(row, "ok") && Number(row, "block") == block
			&& Number(row, "cellX") == target.Value.X && Number(row, "cellY") == target.Value.Y;
	}

	private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

	private static bool Heard(JsonElement? reading) => Flag(reading, "ok") && Number(reading, "plays") is > 0;

	private static bool Flag(JsonElement? reading, string property) => Value(reading, property).ValueKind == JsonValueKind.True;

	private static int? Number(JsonElement? reading, string property) =>
		Value(reading, property) is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out var integer) ? integer : null;

	private static JsonElement Value(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty(property, out var value) ? value : default;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
