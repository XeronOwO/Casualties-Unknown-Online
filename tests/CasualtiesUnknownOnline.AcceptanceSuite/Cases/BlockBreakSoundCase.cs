using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Native rock breaks reach the other client's terrain and audio, including adjacent breaks in one frame.</summary>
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
		var first = target!.Value;
		var cells = new List<(int X, int Y)> { first };
		if (memberBreaks)
		{
			cells.Add(await FindAdjacentRockAsync(first).ConfigureAwait(false));
		}

		foreach (var cell in cells)
		{
			var before = await WaitAsync(() => Receiver("block-read-at", CellArguments(cell)),
				row => Holds(row, cell, Rock), token).ConfigureAwait(false);
			context.Read(direction + " receiver before " + cell, before);
			Require(Holds(before, cell, Rock), "the receiver never held rock at the shared cell: " + before);
		}

		var armed = await Receiver("sound-log", ("mode", "start"), ("match", "rock")).ConfigureAwait(false);
		Require(Flag(armed, "ok"), "the receiver could not arm the sound recorder: " + armed);

		try
		{
			if (memberBreaks)
			{
				var (x, y) = cells[1];
				var hits = await Breaker("block-break-pair", [.. CellArguments(first), ("otherX", Format(x)), ("otherY", Format(y))]).ConfigureAwait(false);
				context.Read(direction + " adjacent native hits", hits);
				Require(Flag(hits, "ok") && Number(hits, "firstBefore") == Rock && Number(hits, "secondBefore") == Rock
					&& Number(hits, "firstAfter") == 0 && Number(hits, "secondAfter") == 0, "both native rocks must break: " + hits);
			}
			else
			{
				var hit = await Breaker("block-break-at", [.. CellArguments(first), ("dmg", "5000")]).ConfigureAwait(false);
				context.Read(direction + " native hit", hit);
				Require(Flag(hit, "ok") && Number(hit, "blockBefore") == Rock && Number(hit, "blockAfter") == 0,
					"the native damage roll did not remove the staged rock: " + hit);
			}

			foreach (var cell in cells)
			{
				var args = CellArguments(cell);
				var after = await WaitAsync(() => Receiver("block-read-at", args), row => Holds(row, cell, 0), token).ConfigureAwait(false);
				var audio = await WaitAsync(() => Receiver("block-break-audio-at", args), Heard, token).ConfigureAwait(false);
				context.Read(direction + " receiver after " + cell, after);
				context.Read(direction + " rock sounds at " + cell, audio);
				Require(Holds(after, cell, 0), "the shared cell remained solid on the receiver: " + after);
				Require(Heard(audio), "the receiver did not play a rock clip at " + cell + ": " + audio);
			}
		}
		finally
		{
			await Receiver("sound-log", ("mode", "stop"), ("match", "rock")).ConfigureAwait(false);
		}

		async Task<(int X, int Y)> FindAdjacentRockAsync((int X, int Y) origin)
		{
			(int X, int Y)[] neighbors = [(origin.X + 1, origin.Y), (origin.X - 1, origin.Y), (origin.X, origin.Y + 1), (origin.X, origin.Y - 1)];
			(int X, int Y)? free = null;
			foreach (var cell in neighbors)
			{
				var reading = await Breaker("block-read-at", CellArguments(cell)).ConfigureAwait(false);
				if (Holds(reading, cell, Rock))
				{
					return cell;
				}
				if (Holds(reading, cell, 0))
				{
					free ??= cell;
				}
			}

			Require(free is not null, "no adjacent rock or empty cell was found at " + origin);
			var position = free!.Value;
			var staged = await Breaker("block-set-at", [.. CellArguments(position), ("block", Format(Rock))]).ConfigureAwait(false);
			context.Read(direction + " staged adjacent rock", staged);
			Require(Flag(staged, "ok") && Number(staged, "blockBefore") == 0 && Number(staged, "blockAfter") == Rock,
				"adjacent rock placement failed: " + staged);
			return position;
		}
	}

	private static async Task<JsonElement?> WaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, CancellationToken token)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(125));
		var budget = Stopwatch.StartNew();
		JsonElement? observed;
		do
		{
			observed = await read().ConfigureAwait(false);
		}
		while (!ready(observed) && budget.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		return observed;
	}

	private static (string, string)[] CellArguments((int X, int Y) cell) => [("x", Format(cell.X)), ("y", Format(cell.Y))];
	private static bool Holds(JsonElement? row, (int X, int Y) cell, int block) => Flag(row, "ok") && Number(row, "block") == block
		&& Number(row, "cellX") == cell.X && Number(row, "cellY") == cell.Y;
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
