using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The host's view of a teammate. The game itself has no second player, so the body the host draws for the member is CUO's
/// own clone; the player's claim is that the teammate is where they really are and that the picture follows them when they
/// walk. The old row only asked whether a marker existed — it never compared the clone with the member's own position
/// (fault sheet, 2026-11-23), so a clone frozen at the spawn point passed.
/// </summary>
internal sealed class CloneProbeCase : AcceptanceCase
{
	private const double PlacementTolerance = 1.5;

	public override string Name => "clone-probe";

	/// <summary>The member walks for nine hundred milliseconds and is not put back; the distance it ends at is floor data.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		_ = await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var placed = await WaitForCloneAtMemberAsync(context, cancellationToken).ConfigureAwait(false);
		Require(placed is not null, "the host's copy of the teammate never stood where the teammate stands: " + Raw(placed));

		var components = StringValue(placed, "components");
		Require(components.Contains("RemoteCloneRender", StringComparison.Ordinal) || components.Contains("RemoteBodyDriver", StringComparison.Ordinal),
			"the host's copy of the teammate does not carry CUO's own marker: " + Trim(components));

		var facing = await context.RecipeAsync("remote-clone-probe", cancellationToken, ("mode", "facing")).ConfigureAwait(false);
		context.Read("remote-clone-probe-facing", facing);
		Require(Boolean(facing, "ok"), "the clone's facing probe did not answer ok: " + Raw(facing));
		var memberView = await context.MemberRecipeAsync("remote-clone-probe", cancellationToken, ("mode", "where")).ConfigureAwait(false);
		context.Read("member view of the host's slots", memberView);
		foreach (var view in new[] { facing, memberView })
		{
			Require(Number(view, "localAutoDrops") > 0 && Number(view, "cloneAutoDrops") == 0,
				"only the local body may drop items on collapse: " + Raw(view));
		}

		// The member walks; the host's picture has to follow. The member's own movement key is held for a moment, the way a
		// player holds a direction, and the row waits for the picture instead of reading it on one frame. The member's own
		// body is read first: a batch that stages the key but never moves the member (measured 2026-11-28, full-60) would
		// otherwise be reported as a frozen clone.
		var before = Number(placed, "x");
		var memberBefore = await context.MemberRecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
		context.Read("member before the walk", memberBefore);
		var memberBeforeX = Number(memberBefore, "posX");
		var memberBeforeY = Number(memberBefore, "posY");
		var walked = await WalkMemberAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("member after the walk", walked);
		var memberAfterX = Number(walked, "posX");
		if (memberBeforeX is not null && memberBeforeY is not null
			&& (memberAfterX is null || Math.Abs(memberAfterX.Value - memberBeforeX.Value) < 1.0))
		{
			// The staged key did not move the member (measured 2026-11-28 in a batch: 900 ms of `right` moved the body
			// 0.1 units). Move the member the way CUO's own diagnostics do — a body placement — so the row still asks
			// its real question: does the host's picture follow a teammate whose position changed?
			var placedMember = await context.MemberRecipeAsync(
				"body-place",
				cancellationToken,
				("x", (memberBeforeX.Value + 3.0).ToString(CultureInfo.InvariantCulture)),
				("y", memberBeforeY.Value.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			context.Read("member placed to walk", placedMember);
			walked = await context.MemberRecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
			context.Read("member after the placement", walked);
			memberAfterX = Number(walked, "posX");
		}

		Require(memberBeforeX is not null && memberAfterX is not null && Math.Abs(memberAfterX.Value - memberBeforeX.Value) >= 1.0,
			"the member's own body did not walk while its right key was held: before " + Raw(memberBefore) + ", after " + Raw(walked));
		Require(before is not null, "missing clone start: " + Raw(placed));
		var (caughtUp, moved, member) = await WaitForCloneToFollowAsync(
			context, before!.Value, memberBeforeX!.Value, cancellationToken).ConfigureAwait(false);
		context.Read("host clone after the walk", moved);
		context.Read("member at the same sample", member);
		Require(caughtUp, "the host clone did not follow the member to its destination: before x " + before + ", after " + Raw(moved) + "; member " + Raw(member));
		context.Note($"clone x {before} -> {Number(moved, "x")}, member x {memberBeforeX} -> {Number(member, "posX")}");
	}

	// The clone must stand where the member's own body says it stands; the row waits for the display to catch up rather
	// than reading one frame of a scene that is still settling.
	private static async Task<JsonElement?> WaitForCloneAtMemberAsync(CaseContext context, CancellationToken cancellationToken)
	{
		JsonElement? last = null;
		for (var attempt = 0; attempt < 20; attempt += 1)
		{
			var member = await context.MemberRecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
			last = await context.RecipeAsync("remote-clone-probe", cancellationToken, ("mode", "where")).ConfigureAwait(false);
			var memberX = Number(member, "posX");
			var memberY = Number(member, "posY");
			var cloneX = Number(last, "x");
			var cloneY = Number(last, "y");
			if (memberX is not null && memberY is not null && cloneX is not null && cloneY is not null
				&& Math.Abs(cloneX.Value - memberX.Value) <= PlacementTolerance
				&& Math.Abs(cloneY.Value - memberY.Value) <= PlacementTolerance)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return null;
	}

	private static async Task<JsonElement?> WalkMemberAsync(CaseContext context, CancellationToken cancellationToken)
	{
		try
		{
			var down = await context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", "right"), ("action", "down")).ConfigureAwait(false);
			Require(Boolean(down, "ok"), "the member's walk key could not be staged down: " + Raw(down));
			await Task.Delay(TimeSpan.FromMilliseconds(900), cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			var up = await context.MemberRecipeAsync("stage-bind", cleanup.Token, ("bind", "right"), ("action", "up")).ConfigureAwait(false);
			Require(Boolean(up, "ok"), "the member's walk key could not be staged up: " + Raw(up));
		}

		return await context.MemberRecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
	}

	private static async Task<(bool CaughtUp, JsonElement? Clone, JsonElement? Member)> WaitForCloneToFollowAsync(
		CaseContext context, double cloneBeforeX, double memberBeforeX, CancellationToken cancellationToken)
	{
		JsonElement? last = null;
		JsonElement? member = null;
		var matches = 0;
		for (var attempt = 0; attempt < 20; attempt += 1)
		{
			// Physics can move the member again after the key release or placement. Compare live pairs on consecutive samples.
			var pair = await Task.WhenAll(
				context.RecipeAsync("remote-clone-probe", cancellationToken, ("mode", "where")),
				context.MemberRecipeAsync("body-motion", cancellationToken)).ConfigureAwait(false);
			last = pair[0];
			member = pair[1];
			if (Followed(cloneBeforeX, memberBeforeX, last, member))
			{
				if (++matches == 2)
				{
					return (true, last, member);
				}
			}
			else
			{
				matches = 0;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return (false, last, member);
	}

	internal static bool Followed(double cloneBeforeX, double memberBeforeX, JsonElement? clone, JsonElement? member) =>
		Number(clone, "x") is { } x && Number(clone, "y") is { } y
		&& Number(member, "posX") is { } memberX && Number(member, "posY") is { } memberY
		&& Math.Abs(memberX - memberBeforeX) >= 1.0
		&& (x - cloneBeforeX) / (memberX - memberBeforeX) >= 0.5
		&& Math.Abs(x - memberX) <= PlacementTolerance && Math.Abs(y - memberY) <= PlacementTolerance;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static string Trim(string text) => text.Length <= 200 ? text : text[..200] + "…";

	private static string StringValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static double? Number(JsonElement? reading, string property)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty(property, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.Number => value.GetDouble(),
			JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
			_ => null,
		};
	}

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
