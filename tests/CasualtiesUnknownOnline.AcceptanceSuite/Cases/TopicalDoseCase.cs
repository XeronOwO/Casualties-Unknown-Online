using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// A topical dose released on the member's medical view lands on the limb the doctor picked: the
/// member's own client reads the dose's marker rise, and the host's panel names the same limb. A row
/// from the medical sweep (`save-mid-run-consistent-cut`'s topical half and the 1.0 regression's
/// batch 1), proven on the release build over the sandboxed IP-direct session.
///
/// <para>
/// The case stages nothing the game would not do: the two players stand where they spawned, the
/// doctor carries a cream, and the view does the work. It waits for BOTH clients to report they are
/// in the world before it reads anything — an action taken mid-load reads the pod's inside on one
/// side and the surface on the other, which is what made an earlier version blame the terrain.
/// </para>
/// </summary>
internal sealed class TopicalDoseCase : AcceptanceCase
{
	public override string Name => "medical-dose";

	/// <summary>The topical dose the row applies, the item it staged, and the place it put the member at.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// Both sides must be in the world and the host's start gate released before any reading:
		// the two clients join at different moments, so the pair is only comparable once both land.
		var hostReady = await context.Session
			.WaitUntilAsync(context.Session.HostUrl, state => SessionDriver.StateTrue(state, "inWorld") && !SessionDriver.StateTrue(state, "gateWaiting"), TimeSpan.FromSeconds(60), cancellationToken)
			.ConfigureAwait(false);
		context.Read("host-state", hostReady);
		Require(SessionDriver.StateTrue(hostReady, "inWorld"), "the host is not in a world");

		var memberReady = await context.Session
			.WaitUntilAsync(context.Session.MemberUrl, state => SessionDriver.StateTrue(state, "inWorld"), TimeSpan.FromSeconds(60), cancellationToken)
			.ConfigureAwait(false);
		context.Read("member-state", memberReady);
		Require(SessionDriver.StateTrue(memberReady, "inWorld"), "the member is not in the world");

		// In-world is not the same fact as the body existing: the member's own scene reports the
		// world before its body is placed, and a seeded limb (or a dose) on that body needs the
		// local body to be there. Wait for the member's own spawn before touching a limb.
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var member = await context.MemberAsync(cancellationToken).ConfigureAwait(false);
		context.Note("member: " + member);

		// The chart opens on a closed view from a living viewer.
		var closed = await context.RecipeAsync("wound-read", cancellationToken, ("toggle", "off"));
		context.Note("pre-close: " + Raw(closed));
		var healed = await context.RecipeAsync("native-heal", cancellationToken);
		context.Note("host heal: " + Raw(healed));

		// The member's own body carries whatever an earlier session left in it (a treated limb reads
		// a non-zero marker), and the game's own heal resets every limb's marker to zero — the dose
		// then sets an absolute value the case can name.
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		var memberHeal = await context.MemberRecipeAsync("native-heal", cancellationToken);
		context.Note("member heal: " + Raw(memberHeal));

		// The doctor carries the cream; the release path picks a carried item by slot, so the bag is
		// emptied through the player's own drop entry and the cream becomes the item the release finds.
		await context.ClearBodyAsync(cancellationToken).ConfigureAwait(false);

		var cream = await context.RecipeAsync("item-provide", cancellationToken, ("type", "paincream"), ("mode", "create"));
		context.Read("paincream", cream);
		Require(Boolean(cream, "ok"), "the host could not take a paincream");

		// Where the two actually stand: the reading that names a blocked use later, if it happens.
		var host = await context.WaitForHostBodyAsync(cancellationToken);
		context.Read("host-body", host);
		var memberBody = await context.MemberRecipeAsync("body-read", cancellationToken);
		context.Read("member-body", memberBody);

		// A body that has been through earlier cases can carry a prosthetic where a limb used to be;
		// `Limb.ImpactDamage` has no body to damage there and throws. Pick an intact limb by the
		// member's own reading instead of assuming slot 3 — the dose is about a wound, not a slot.
		var limbIndex = -1;
		for (var candidate = 0; candidate < 6; candidate++)
		{
			var candidateIndex = candidate;
			var probe = await context.MemberRecipeAsync("limb-read", cancellationToken,
				("source", "local"),
				("limb", candidateIndex.ToString(CultureInfo.InvariantCulture)),
				("target", context.MemberId));
			if (probe is not { ValueKind: JsonValueKind.Object } element
				|| !element.TryGetProperty("dismembered", out var dismembered)
				|| dismembered.ValueKind != JsonValueKind.False
				|| !element.TryGetProperty("hasBody", out var hasBody)
				|| hasBody.ValueKind != JsonValueKind.True
				|| (element.TryGetProperty("isHead", out var isHead) && isHead.ValueKind == JsonValueKind.True)
				|| !element.TryGetProperty("skinHealth", out var skin)
				|| !skin.TryGetDouble(out _))
			{
				continue;
			}

			limbIndex = candidateIndex;
			break;
		}

		Require(limbIndex >= 0, "the member has no intact limb to treat");
		context.Note($"member limb {limbIndex} is intact; the dose will land there");
		var limb = limbIndex.ToString(CultureInfo.InvariantCulture);

		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("topical treatment", cancellationToken,
			allowCloseWithoutSight: false).ConfigureAwait(false));

		var opened = await context.RecipeAsync("medical-open", cancellationToken, ("steamId", context.MemberId), ("name", ""));
		if (!Boolean(opened, "opened"))
		{
			// The chart case closes its own view; the game can still be in the close animation when
			// this case asks for a fresh open. One clean close and a second ask is the game's path.
			context.Note("the first open answered false: " + Raw(opened));
			var view = await context.RecipeAsync("wound-read", cancellationToken, ("toggle", "off"));
			Require(Boolean(view, "ok") && !Boolean(view, "active"), "the wound view did not close: " + Raw(view));
			opened = await context.RecipeAsync("medical-open", cancellationToken, ("steamId", context.MemberId), ("name", ""));
		}

		context.Read("medical-open", opened);
		Require(Boolean(opened, "opened"), "the member's medical view did not open");

		// The member's own limb, before the dose. A healthy limb takes no cream at all (the game's own
		// use path skips it), so a wound is seeded first — the dose must land on a wound the view shows.
		var before = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId));
		if (Number(before, "skinHealth") >= 99 && Number(before, "bleedAmount") <= 0.05)
		{
			// The seed dereferences the limb's own body, and a member that joined a moment ago can still
			// be between frames (a null inside `ImpactDamage`). Retry before calling it a finding; the
			// console-heal case measured the same shape on a freshly joined body.
			JsonElement? seeded = null;
			for (var seedAttempt = 0; seedAttempt < 4; seedAttempt++)
			{
				try
				{
					seeded = await context.MemberRecipeAsync("wound-seed", cancellationToken, ("limb", limb), ("force", "300"), ("infection", "0"));
					break;
				}
				catch (Exception) when (seedAttempt < 3)
				{
					await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
				}
			}

			context.Note("seeded the wound: " + Raw(seeded));
			Require(Boolean(seeded, "ok"), "the wound seed did not land: " + Raw(seeded));
			before = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId));
		}

		context.Read("member-limb-before", before);
		var beforeDisinfection = Number(before, "disinfectionTime");
		var sight = await context.RecipeAsync("visibility-read", cancellationToken, ("target", context.MemberId));
		if (!Boolean(sight, "clear"))
		{
			context.Note(await context.Session.BringTheMemberBesideTheHostAsync("injured patient", cancellationToken,
				allowCloseWithoutSight: false).ConfigureAwait(false));
		}

		// The game's own wound view must point at the limb that receives the dose: the release recipe
		// follows the displayed limb, and a view left on another limb sends the cream elsewhere.
		var pointed = await context.RecipeAsync("remote-gesture", cancellationToken,
			("mode", "wound-view"),
			("item", "paincream"),
			("cast", "0"),
			("moved", "1"),
			("owner", ""),
			("limb", limb),
			("frame", ""));
		context.Note("wound-view: " + Raw(pointed));

		// The release on the displayed limb; the case reads the adapter's own answer and then the
		// member's limb — the dose is the member's marker, not the host's rendering.
		var measuredMark = AcceptanceLog.Mark(context.HostLogPath);
		var released = await context.RecipeAsync("remote-medical-release", cancellationToken, ("item", "paincream"), ("limb", limb));
		context.Read("release", released);
		Require(Boolean(released, "ok"), "the release answered not-ok");

		var measured = await AcceptanceLog.WaitAsync(context.HostLogPath, measuredMark, "[MedicalView] measured", TimeSpan.FromSeconds(5), cancellationToken)
			.ConfigureAwait(false) ?? string.Empty;
		context.Note("measured: " + measured);
		Require(measured.Contains("paincream", StringComparison.Ordinal) && measured.Contains($"limb {limbIndex}", StringComparison.Ordinal),
			"the adapter did not measure the cream on the member's selected limb: " + measured);

		var millilitres = Millilitres(measured);
		Require(millilitres is > 0, "the adapter's measurement names no volume in millilitres: " + measured);
		// The native action applies this amount of disinfection, which decays during the read.
		var expected = 300.0 * Math.Min(1.0, millilitres!.Value * 0.1);
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		var deadline = Stopwatch.StartNew();
		JsonElement? after;
		double afterDisinfection;
		do
		{
			after = await context.MemberRecipeAsync("limb-read", cancellationToken, ("source", "local"), ("limb", limb), ("target", context.MemberId));
			afterDisinfection = Number(after, "disinfectionTime");
		}
		while (Math.Abs(afterDisinfection - expected) > 40 && deadline.Elapsed < TimeSpan.FromSeconds(8)
			&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		context.Read("member-limb-after", after);
		var receipt = await context.Session.LogTailAsync(context.Session.MemberUrl, "local body received 1 topical stack", 3,
			cancellationToken).ConfigureAwait(false);
		context.Read("member-received", receipt);
		Require(Math.Abs(afterDisinfection - expected) <= 40,
			$"the member's limb reads {afterDisinfection:0.#} disinfection for {millilitres:0.##} ml, expected {expected:0.#}");
		Require(Raw(receipt).Contains($"(limb {limbIndex})", StringComparison.Ordinal),
			$"the member's own client never logged the dose on its limb {limbIndex}: {receipt}");
		context.Note($"the member received the dose on limb {limbIndex}; its marker reads {beforeDisinfection} -> {afterDisinfection}");
	}

	/// <summary>The volume the adapter measured on the line, in millilitres.</summary>
	private static double? Millilitres(string line)
	{
		var match = Regex.Match(line, @"(?<ml>\d+(?:\.\d+)?)\s*ml", RegexOptions.CultureInvariant);
		return match.Success && double.TryParse(match.Groups["ml"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
	}

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: throw new AssertionException($"the reading has no number '{property}': {Raw(reading)}");

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}


