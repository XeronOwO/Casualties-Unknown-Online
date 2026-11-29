using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Both clients hold the same native terrain table before and after the host mines a cell.</summary>
internal sealed class WorldFingerprintCase(string name = "world-fingerprint") : AcceptanceCase
{
	public override string Name => name;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var scan = await context.RecipeAsync("fingerprint-cells", cancellationToken,
			("count", "1"), ("minOffset", "6"), ("radius", "48")).ConfigureAwait(false);
		context.Read("host terrain scan", scan);
		if (!IsOk(scan) || !scan!.Value.TryGetProperty("cells", out var cells) || cells.ValueKind != JsonValueKind.Array || cells.GetArrayLength() == 0)
		{
			throw new AssertionException("no diggable terrain was found within 48 units of the host: " + scan?.GetRawText());
		}

		var target = cells[0];
		var x = target.GetProperty("x").GetInt32();
		var y = target.GetProperty("y").GetInt32();
		var block = target.GetProperty("block").GetInt32();
		var targetArgs = new (string, string)[] { ("x", Format(x)), ("y", Format(y)) };
		(string Key, string Value)[] readArgs = [.. targetArgs, ("damage", "0")];

		var before = await Task.WhenAll(
			context.RecipeAsync("fingerprint-block", cancellationToken, readArgs),
			context.MemberRecipeAsync("fingerprint-block", cancellationToken, readArgs)).ConfigureAwait(false);
		var hostBefore = before[0];
		var memberBefore = before[1];
		context.Read("host cell before mining", hostBefore);
		context.Read("member cell before mining", memberBefore);
		var cellX = Number(hostBefore, "cellX");
		var cellY = Number(hostBefore, "cellY");
		Require(block > 0 && cellX.HasValue && cellY.HasValue && Block(hostBefore) == block && MatchesCell(memberBefore, block),
			$"the clients did not have the same terrain at ({x}, {y}): host {hostBefore}, member {memberBefore}");
		var original = await CompareFingerprintsAsync(context, "before mining", cancellationToken).ConfigureAwait(false);

		// The native damage entry drives the same world mutation and relay as mining.
		var mined = await context.RecipeAsync("fingerprint-block", cancellationToken,
			[.. targetArgs, ("damage", "1000")]).ConfigureAwait(false);
		context.Read("host cell after mining", mined);
		Require(MatchesCell(mined, 0), $"native damage did not clear ({x}, {y}): {mined}");

		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(125));
		var timeout = Stopwatch.StartNew();
		JsonElement? memberAfter;
		do
		{
			memberAfter = await context.MemberRecipeAsync("fingerprint-block", cancellationToken, readArgs).ConfigureAwait(false);
		}
		while (!MatchesCell(memberAfter, 0) && timeout.Elapsed < TimeSpan.FromSeconds(5)
			&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		context.Read("member cell after mining", memberAfter);
		Require(MatchesCell(memberAfter, 0), $"the member still holds terrain at ({x}, {y}): {memberAfter}");
		var changed = await CompareFingerprintsAsync(context, "after mining", cancellationToken).ConfigureAwait(false);
		Require(changed != original, $"the whole-world fingerprint did not reflect mining at ({x}, {y})");

		bool MatchesCell(JsonElement? reading, int expectedBlock) =>
			Block(reading) == expectedBlock && Number(reading, "cellX") == cellX && Number(reading, "cellY") == cellY;
	}

	private static async Task<string> CompareFingerprintsAsync(CaseContext context, string stage, CancellationToken token)
	{
		var pair = await Task.WhenAll(
			context.RecipeAsync("world-fingerprint", token),
			context.MemberRecipeAsync("world-fingerprint", token)).ConfigureAwait(false);
		context.Read("host terrain " + stage, pair[0]);
		context.Read("member terrain " + stage, pair[1]);
		var host = Fingerprint(pair[0]);
		var member = Fingerprint(pair[1]);
		Require(host.Length > 0 && member.Length > 0, "a client did not return a whole-world fingerprint " + stage);
		Require(host == member, $"the native terrain tables differ {stage}: host {host}; member {member}");
		return host;
	}

	private static string Fingerprint(JsonElement? reading) =>
		IsOk(reading) && reading!.Value.TryGetProperty("fingerprint", out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

	private static bool IsOk(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;

	private static int? Block(JsonElement? reading) => IsOk(reading) ? Number(reading, "block") : null;

	private static int? Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } row && row.TryGetProperty(property, out var value)
			&& value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
