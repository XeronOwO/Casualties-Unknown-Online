using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// A host's own block break plays on the member's machine: the host finds or places a rock block in the cell the
/// game's own damage roll addresses, the member arms its one-shot recorder for that block kind's own hit
/// clip, and the host rolls the game's damage until the block is gone. The break path plays the broken
/// block's `hitsound` on the side that computed it; this row requires the member's recorder to carry that
/// same clip, which is the audible half the 2026-09-21 report left as a residual.
///
/// Both clients must hold rock at the same fixed cell before damage is applied.
/// </summary>
internal sealed class BlockBreakSoundCase : AcceptanceCase
{
	private const int RockBlock = 1;
	private const string RockClip = "rock";

	public override string Name => "block-break-sound";

	/// <summary>This row breaks or places blocks, so it needs a cell the world can dig under the pair.</summary>
	public override bool NeedsDiggableGround => true;

	public override CaseCost Cost => CaseCost.InRun;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);

		var offsets = new (int X, int Y)[] { (0, -1), (1, 0), (-1, 0), (0, 1), (1, -1), (-1, -1), (2, 1), (-2, 1), (0, 2) };
		(int X, int Y)? empty = null;
		(int X, int Y)? target = null;
		foreach (var (x, y) in offsets)
		{
			var cell = await context.RecipeAsync("block-read", cancellationToken, ("dx", Format(x)), ("dy", Format(y))).ConfigureAwait(false);
			if (Boolean(cell, "ok") != true || Number(cell, "cellX") is not { } cellX || Number(cell, "cellY") is not { } cellY)
			{
				continue;
			}

			if (Number(cell, "block") == RockBlock)
			{
				target = ((int)cellX, (int)cellY);
				break;
			}

			if (Number(cell, "block") == 0)
			{
				empty ??= ((int)cellX, (int)cellY);
			}
		}

		if (target is null && empty is { } air)
		{
			var placed = await context.RecipeAsync("block-set-at", cancellationToken, ("x", Format(air.X)), ("y", Format(air.Y)),
				("block", Format(RockBlock))).ConfigureAwait(false);
			context.Read("staged rock", placed);
			Require(Number(placed, "blockAfter") == RockBlock, "the host did not place the rock: " + Raw(placed));
			target = air;
		}

		Require(target is not null, "no rock or empty cell was found beside the host");
		var cellXText = Format(target!.Value.X);
		var cellYText = Format(target.Value.Y);
		async Task<JsonElement?> ReadMemberBlockAsync() => await context.MemberRecipeAsync("block-read-at", cancellationToken,
			("x", cellXText), ("y", cellYText)).ConfigureAwait(false);

		var memberBefore = await ReadMemberBlockAsync().ConfigureAwait(false);
		using (var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(125)))
		{
			var budget = Stopwatch.StartNew();
			while (Number(memberBefore, "block") != RockBlock && budget.Elapsed < TimeSpan.FromSeconds(8)
				&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
			{
				memberBefore = await ReadMemberBlockAsync().ConfigureAwait(false);
			}
		}
		context.Read("member rock before break", memberBefore);
		Require(Number(memberBefore, "block") == RockBlock, "the member never held rock at the shared cell: " + Raw(memberBefore));

		var memberArmed = await context.MemberRecipeAsync("sound-log", cancellationToken, ("mode", "start"), ("match", RockClip)).ConfigureAwait(false);
		context.Read("member armed", memberArmed);

		var broke = false;
		for (var attempt = 0; attempt < 4 && !broke; attempt++)
		{
			var hit = await context.RecipeAsync("block-break-at", cancellationToken,
				("x", cellXText),
				("y", cellYText),
				("dmg", "5000")).ConfigureAwait(false);
			context.Read("hit " + attempt.ToString(CultureInfo.InvariantCulture), hit);
			Require(Boolean(hit, "ok") == true, "the host's own damage roll failed: " + Raw(hit));
			broke = Number(hit, "blockBefore") == RockBlock && Number(hit, "blockAfter") == 0;
		}

		Require(broke, "the host's own damage roll never removed the staged rock");

		// The break's presentation is a reliable one-shot, not a synchronous return: poll the member's
		// recorder rather than racing one read.
		var heard = await context.MemberRecipeAsync("sound-log", cancellationToken, ("mode", "read"), ("match", RockClip)).ConfigureAwait(false);
		var line = Text(heard, "line");
		var deadline = Stopwatch.StartNew();
		while (!line.Contains(RockClip + "@", StringComparison.Ordinal) && deadline.Elapsed < TimeSpan.FromSeconds(8))
		{
			await Task.Delay(100, cancellationToken).ConfigureAwait(false);
			heard = await context.MemberRecipeAsync("sound-log", cancellationToken, ("mode", "read"), ("match", RockClip)).ConfigureAwait(false);
			line = Text(heard, "line");
		}

		context.Read("member heard", heard);
		Require(line.Contains(RockClip + "@", StringComparison.Ordinal),
			"the member's recorder did not carry the broken block's own clip: " + Raw(heard));
		var memberAfter = await ReadMemberBlockAsync().ConfigureAwait(false);
		context.Read("member cell after break", memberAfter);
		Require(Number(memberAfter, "block") == 0, "the shared cell remained solid on the member: " + Raw(memberAfter));
	}

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static bool? Boolean(JsonElement? reading, string property)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty(property, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.True => true,
			JsonValueKind.False => false,
			_ => null,
		};
	}

	private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

	private static double? Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: null;

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText()
			: string.Empty;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
