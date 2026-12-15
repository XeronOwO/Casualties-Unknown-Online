using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The bandage treatment, read on the patient's own client.
/// <para>
/// The sweep's batch 1 lists the bandage/tourniquet/splint treatments as not yet read. This row takes
/// the bandage: a real wound through the game's own damage entry (<c>Limb.ImpactDamage</c> behind the
/// <c>wound-seed</c> recipe), the bandage started through the game's own wound-view entry
/// (<c>PlayerCamera.ApplyWoundItem</c>, the <c>limb-use</c> recipe), the item's own minigame completed
/// by the staged hand and attack key the game reads (<c>bandage-hand</c>),
/// and the limb read back with <c>limb-read</c>.
/// </para>
/// <para>
/// The item's minigame advances over frames, so the row takes as long as the game needs; it restores
/// nothing, so the run pays only that time for it.
/// </para>
/// </summary>
internal sealed class MedicalBandageCase : AcceptanceCase
{
	public override string Name => "medical-bandage";

	/// <summary>The wound the row seeds and the bandage it applies.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.InRun;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var hostState = await context.Session
			.WaitUntilAsync(
				context.Session.HostUrl,
				state => SessionDriver.StateTrue(state, "inWorld") && !SessionDriver.StateTrue(state, "gateWaiting"),
				TimeSpan.FromSeconds(60),
				cancellationToken)
			.ConfigureAwait(false);
		Require(SessionDriver.StateTrue(hostState, "inWorld"), "the host is not in a world");

		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		if (members.Length > 0)
		{
			context.UseMember(members[0]);
		}

		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		var memberState = await context.Session
			.WaitUntilAsync(
				context.Session.MemberUrl,
				state => SessionDriver.StateTrue(state, "inWorld"),
				TimeSpan.FromSeconds(30),
				cancellationToken)
			.ConfigureAwait(false);
		Require(SessionDriver.StateTrue(memberState, "inWorld"), "the member is not in the world to be bandaged");
		var patient = Text(memberState, "steamId");
		Require(patient.Length > 0, "missing patient identity");
		Task<JsonElement?> ReadHostAsync(string index) => context.RecipeAsync("limb-read", cancellationToken,
			("source", "saved"), ("limb", index), ("target", patient));

		// The limb layout belongs to the body, and a destroyed or vital limb cannot carry the row: the head is
		// index 0 on the measured body, a previous run's body put the torso at another index, and a limb already
		// at 0 skin health cannot bleed. So the row READS the body and wounds the first healthy, non-vital limb;
		// the search is bounded to eight, which is more limbs than any measured body has.
		var limb = string.Empty;
		JsonElement? wounded = null;
		var bleedBefore = 0d;
		for (var candidate = 0; candidate < 8 && limb.Length == 0; candidate++)
		{
			var index = candidate.ToString(CultureInfo.InvariantCulture);
			var reading = await ReadLimbAsync(context, index, cancellationToken).ConfigureAwait(false);
			if (!Boolean(reading, "ok"))
			{
				continue;
			}

			if (Boolean(reading, "isHead") || Boolean(reading, "isVital") || Boolean(reading, "dismembered"))
			{
				continue;
			}

			var skin = Number(reading, "skinHealth");
			var armor = Number(reading, "armorReduction");
			var jumpSpeed = Number(reading, "jumpSpeed");
			// Limb.ImpactDamage needs force strictly above 2.6× jump speed to bleed and removes
			// 0.33×force / armor skin on a hit. Use the current body's threshold, not a fixed
			// force that may bruise one body and nearly sever another. Native randomness and
			// potential bone injury still apply, so reject unsuitable limbs on readback.
			var minimumForce = Math.Max(110, Math.Ceiling(jumpSpeed * 2.6) + 1);
			var maximumForce = Math.Min(200, Math.Floor((skin - 30) * armor / 0.33));
			if (!(skin >= 50 && armor > 0 && jumpSpeed > 0 && minimumForce <= maximumForce))
			{
				context.Note("native limb " + index + " cannot host a safe bleeding fixture hit: " + Raw(reading));
				continue;
			}
			var seeded = await context.MemberRecipeAsync(
				"wound-seed",
				cancellationToken,
				("limb", index),
				("force", minimumForce.ToString(CultureInfo.InvariantCulture)),
				("infection", "0"))
				.ConfigureAwait(false);
			context.Read("wound-seed on limb " + index, seeded);
			if (!Boolean(seeded, "ok") || Number(seeded, "bleedAmount") <= 0.25 || Number(seeded, "skinHealth") < 20)
			{
				continue;
			}

			var start = Stopwatch.StartNew();
			using var sample = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			JsonElement? afterSeed, onHost;
			bool agreed;
			do
			{
				var pair = await Task.WhenAll(ReadLimbAsync(context, index, cancellationToken), ReadHostAsync(index));
				(afterSeed, onHost) = (pair[0], pair[1]);
				agreed = Boolean(afterSeed, "ok") && Boolean(onHost, "ok")
					&& Math.Abs(Number(onHost, "skinHealth") - Number(seeded, "skinHealth")) < 1
					&& Number(onHost, "bleedAmount") > 0.25 && Number(afterSeed, "bleedAmount") > 0.25
					&& Math.Abs(Number(afterSeed, "bleedAmount") - Number(onHost, "bleedAmount")) < 0.25;
			} while (!agreed && start.Elapsed < TimeSpan.FromSeconds(5) && await sample.WaitForNextTickAsync(cancellationToken));
			context.Read("host wound before wrap", onHost);
			Require(agreed, "host and patient did not agree on the seeded wound: " + Raw(onHost) + " / " + Raw(afterSeed));
			var bleed = Number(afterSeed, "bleedAmount");
			// Skip nearly severed limbs and wounds with too little bleeding to measure a reduction.
			if (!Boolean(afterSeed, "ok") || !(bleed > 0.25) || Number(afterSeed, "skinHealth") < 20 || Number(afterSeed, "bandageSlowAmount") > 0)
			{
				context.Note("native limb " + index + " did not qualify after the wound: " + Raw(afterSeed));
				continue;
			}

			limb = index;
			wounded = afterSeed;
			bleedBefore = bleed;
		}

		context.Read("limb before the bandage", wounded);
		Require(limb.Length > 0, "no limb of the member's body took a bleeding wound, so the treatment has nothing to stop");
		Require(bleedBefore > 0.001, "the seeded wound reads no bleed, so the treatment has nothing to stop: " + Raw(wounded));

		var provided = await context.MemberRecipeAsync(
			"item-provide",
			cancellationToken,
			("type", "bandage"),
			("mode", "create"))
			.ConfigureAwait(false);
		context.Read("bandage provided", provided);
		Require(Boolean(provided, "ok"), "the member could not take a bandage: " + Raw(provided));

		var selected = await context.MemberRecipeAsync("select-limb", cancellationToken, ("limb", limb)).ConfigureAwait(false);
		context.Read("select-limb", selected);
		Require(Boolean(selected, "ok"), "the wound view did not select the wounded limb: " + Raw(selected));

		// Our own window keeps the pointer: with it up, the staged press lands on the panel above the minigame
		// and the roll never turns (measured 2026-11-22 — eighteen attempts, all from the same cause). The row
		// takes the window down before the minigame opens; the shot of the running gesture is what proves the
		// game, not the panel, is receiving it.
		var closed = await context.Session.CloseWindowAsync(context.Session.MemberUrl, cancellationToken).ConfigureAwait(false);
		context.Read("member window closed", closed);
		Require(
			!Boolean(closed, "visible"),
			"the member's Online UI window is still up, so the gesture would press it instead of the minigame: " + Raw(closed));

		var started = await context.MemberRecipeAsync(
			"limb-use",
			cancellationToken,
			("type", "bandage"),
			("mode", "use"))
			.ConfigureAwait(false);
		context.Read("limb-use bandage", started);
		Require(Boolean(started, "ok"), "the game refused the bandage on the selected limb: " + Raw(started));
		Require(
			Boolean(started, "actuallyUsable"),
			"the bandage reports it is not usable on this limb, so the row would measure a refusal: " + Raw(started));

		var live = await context.MemberRecipeAsync("minigame-live", cancellationToken).ConfigureAwait(false);
		context.Read("minigame before the gesture", live);
		Require(Boolean(live, "hasMain") && Text(live, "kind") == "BandageMinigame",
			"the bandage minigame is not open: " + Raw(live));

		JsonElement? wrap = null;
		JsonElement? treatedOnHost = null;
		var after = wounded;
		try
		{
			var drive = await context.MemberRecipeAsync(
				"bandage-hand", cancellationToken, ("mode", "start"), ("radius", "250"), ("step", "15"))
				.ConfigureAwait(false);
			context.Read("bandage gesture armed", drive);
			Require(Boolean(drive, "ok"), "the bandage hand could not start: " + Raw(drive));

			// The driver holds the attack key after the native hand update reads the press. The
			// game advances its own wrap, then Limb.Update spends the bandage reserve on bleeding.
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			var deadline = Stopwatch.StartNew();
			do
			{
				if (!Boolean(wrap, "didWrap"))
				{
					wrap = await context.MemberRecipeAsync("minigame-live", cancellationToken).ConfigureAwait(false);
				}

				if (Boolean(wrap, "didWrap"))
				{
					var pair = await Task.WhenAll(ReadLimbAsync(context, limb, cancellationToken), ReadHostAsync(limb));
					(after, treatedOnHost) = (pair[0], pair[1]);
					if (Treated(after, bleedBefore) && Treated(treatedOnHost, bleedBefore))
					{
						break;
					}
				}
			}
			while (deadline.Elapsed < TimeSpan.FromSeconds(20)
				&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			try
			{
				await context.MemberRecipeAsync(
					"bandage-hand", cleanup.Token, ("mode", "stop"), ("radius", "0"), ("step", "0"))
					.ConfigureAwait(false);
			}
			finally
			{
				// A successful wrap leaves the roll open for another pass until the player exits.
				var current = await context.MemberRecipeAsync("minigame-live", cleanup.Token).ConfigureAwait(false);
				if (Text(current, "kind") == "BandageMinigame")
				{
					await context.MemberRecipeAsync("minigame-end", cleanup.Token).ConfigureAwait(false);
					current = await context.MemberRecipeAsync("minigame-live", cleanup.Token).ConfigureAwait(false);
				}
				context.Read("member minigame after bandage exit", current);
				Require(Boolean(current, "ok") && Text(current, "kind") == "none", "bandage exit failed: " + Raw(current));
			}
		}

		context.Read("minigame after the wrap", wrap);
		context.Read("limb after the bandage", after);
		context.Read("host limb after the bandage", treatedOnHost);
		Require(Boolean(wrap, "didWrap"), "the minigame did not record a completed wrap: " + Raw(wrap));
		Require(Treated(after, bleedBefore), "the wrapped limb did not gain a bandage effect and reduce bleeding: " + Raw(after));
		Require(Treated(treatedOnHost, bleedBefore), "the host did not retain the wrap and reduced bleeding: " + Raw(treatedOnHost));
	}

	private static bool Treated(JsonElement? limb, double bleedBefore) => Boolean(limb, "ok")
		&& Number(limb, "bandageSlowAmount") > 0.5 && Number(limb, "bleedAmount") < bleedBefore;

	private static Task<JsonElement?> ReadLimbAsync(CaseContext context, string limb, CancellationToken cancellationToken)
	{
		return context.MemberRecipeAsync(
			"limb-read",
			cancellationToken,
			("source", "local"),
			("limb", limb),
			("target", "0"));
	}

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var field)
			&& field.ValueKind == JsonValueKind.True;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var field)
			&& field.ValueKind == JsonValueKind.Number && field.TryGetDouble(out var number) ? number : double.NaN;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var field)
			&& field.ValueKind == JsonValueKind.String ? field.GetString() ?? "" : "";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
