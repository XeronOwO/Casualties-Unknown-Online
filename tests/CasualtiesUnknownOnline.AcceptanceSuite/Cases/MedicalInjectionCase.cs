using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The operator releases each syringe on the guest's wound chart. The fixture supplies the minigame's
/// dose increments. The guest applies the native effects of the drained mixture, first an immediate
/// opiate increase and then a timed radwater effect. The doctor should receive no radiation.
/// </summary>
internal sealed class MedicalInjectionCase : AcceptanceCase
{
	public override string Name => "medical-injection";

	/// <summary>The syringe the row staged and the dose it put into a body.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override CaseCost Cost => CaseCost.NewWorld;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		var memberId = await SingleMemberAsync(context, cancellationToken).ConfigureAwait(false);
		context.UseMember(memberId);

		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var limb = await PickLimbAsync(context, cancellationToken).ConfigureAwait(false);
		// A severed limb does not heal back, and restarting the run to grow the member a new one is not a player's
		// operation: the row says what it needs, and the runner's world guarantee owns what body a row gets.
		Require(limb >= 0, "the member's body has no limb an injection could go into; an earlier row took them and a player cannot regrow them");

		// The doctor's kit is emptied through the player's own drop so the syringe is the item the
		// release finds, and the member's own client names the value the injection will move.
		await context.ClearBodyAsync(cancellationToken).ConfigureAwait(false);
		var provided = await context.RecipeAsync("item-provide", cancellationToken, ("type", "fentanyl"), ("mode", "create")).ConfigureAwait(false);
		Require(Boolean(provided, "ok"), "the host could not take a fentanyl syringe: " + Raw(provided));

		var before = await context.MemberRecipeAsync("body-effects", cancellationToken).ConfigureAwait(false);
		context.Read("member-effects-before", before);
		var beforeOpiate = Number(before, "opiate");

		// Opening the chart can succeed without sight. The injection request checks the operator's linecast.
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("the injection", cancellationToken,
			allowCloseWithoutSight: false).ConfigureAwait(false));
		var opened = await context.RecipeAsync("medical-open", cancellationToken, ("steamId", memberId), ("name", "")).ConfigureAwait(false);
		context.Read("medical-open", opened);
		Require(Boolean(opened, "opened"), "the member's medical view did not open: " + Raw(opened));

		await InjectAsync(context, "fentanyl", limb, cancellationToken).ConfigureAwait(false);

		// The game's syringe is a 100 ml container holding 90 ml water and 10 ml fentanyl
		// (Item.cs:1269-1284), and the minigame injects `mult * 100f` ml of the mixture. Twenty
		// millilitres therefore carry two millilitres of fentanyl, and the native effect is 42 opiate
		// per millilitre (Liquids.cs:392-400): about 84. The dose is driven as two ten-millilitre
		// increments, which is the protocol call the minigame makes.
		const double expectedRise = 84;
		JsonElement? after = null;
		var afterOpiate = beforeOpiate;
		for (var attempt = 0; attempt < 60; attempt++)
		{
			cancellationToken.ThrowIfCancellationRequested();
			after = await context.MemberRecipeAsync("body-effects", cancellationToken).ConfigureAwait(false);
			afterOpiate = Number(after, "opiate");
			if (afterOpiate - beforeOpiate >= expectedRise * 0.8)
			{
				break;
			}

			await Task.Delay(250, cancellationToken).ConfigureAwait(false);
		}

		context.Read("member-effects-after", after);
		Require(afterOpiate - beforeOpiate >= expectedRise * 0.6,
			"the member's body did not take the injection: opiate " + NumberText(beforeOpiate) + " -> " + NumberText(afterOpiate));
		Require(afterOpiate - beforeOpiate <= expectedRise * 1.4,
			"the member's body took more than the delivered dose: opiate " + NumberText(beforeOpiate) + " -> " + NumberText(afterOpiate));
		context.Note("the member received the injection: opiate " + NumberText(beforeOpiate) + " -> " + NumberText(afterOpiate));
		await CheckRadwaterAsync(context, memberId, limb, cancellationToken).ConfigureAwait(false);
	}

	private static async Task CheckRadwaterAsync(CaseContext context, string member, int limb, CancellationToken token)
	{
		var closed = await context.RecipeAsync("close-wound-view", token);
		Require(Boolean(closed, "ok") && !Boolean(closed, "woundView"), "the previous chart did not close: " + Raw(closed));
		await context.ClearBodyAsync(token);
		var provided = await context.RecipeAsync("item-provide", token, ("type", "syringe"), ("mode", "create"));
		Require(Boolean(provided, "ok"), "could not provide the empty syringe: " + Raw(provided));
		var id = await CheckSyringeAsync(20);
		var before = await EffectsAsync("before");
		Require(before.All(s => Number(s, "radwaterTime") == 0), "pre-existing radwater effect");
		var opened = await context.RecipeAsync("medical-open", token, ("steamId", member), ("name", ""));
		Require(Boolean(opened, "opened"), "the second chart did not open: " + Raw(opened));
		await InjectAsync(context, "syringe", limb, token);
		var after = await EffectsAsync("after", Number(before[1], "radiation"));
		Require(Number(after[1], "radiation") - Number(before[1], "radiation") >= 1 && Number(after[1], "radwaterTime") > 0,
			"the guest did not receive the native timed radiation effect");
		Require(Number(after[0], "radwaterTime") == 0 && Math.Abs(Number(after[0], "radiation") - Number(before[0], "radiation")) <= 0.05,
			"the operator received the patient's radiation effect");
		Require(id == await CheckSyringeAsync(0), "the syringe changed during treatment");

		async Task<JsonElement?[]> EffectsAsync(string phase, double? baseline = null)
		{
			var clock = Stopwatch.StartNew();
			JsonElement?[] pair;
			do
			{
				pair = await Task.WhenAll(context.RecipeAsync("body-effects", token), context.MemberRecipeAsync("body-effects", token));
				if (baseline is null || Number(pair[1], "radiation") - baseline.Value >= 1)
				{
					break;
				}
				await Task.Delay(200, token);
			} while (clock.Elapsed < TimeSpan.FromSeconds(8));
			context.Read("operator radwater " + phase, pair[0]);
			context.Read("patient radwater " + phase, pair[1]);
			return pair;
		}

		async Task<string> CheckSyringeAsync(int amount)
		{
			var mode = amount > 0 ? "fill" : "read";
			var clock = Stopwatch.StartNew();
			JsonElement? state;
			do
			{
				state = await context.RecipeAsync("medical-radwater", token, ("mode", mode));
				Require(Boolean(state, "ok"), "syringe unavailable: " + Raw(state));
				if (state is { } row && row.TryGetProperty("id", out var identity))
				{
					mode = "read";
					if (Boolean(state, "ready") && Number(state, "native") == amount && Number(state, "judged") == amount)
					{
						context.Read($"radwater {amount} ml", state);
						return identity.ToString();
					}
				}
				await Task.Delay(200, token);
			} while (clock.Elapsed < TimeSpan.FromSeconds(12));
			throw new AssertionException($"syringe and committed row did not reach {amount} ml: {Raw(state)}");
		}
	}

	/// <summary>Picks an intact, non-head, non-vital limb from the member's own reading.</summary>
	private static async Task<int> PickLimbAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var body = await context.MemberRecipeAsync("limb-bleeding", cancellationToken, ("limb", "-1")).ConfigureAwait(false);
		foreach (var row in LimbRows(body).OrderByDescending(row => Number(row, "i")))
		{
			var index = (int)Number(row, "i");
			if (index < 0 || Boolean(row, "head") || Boolean(row, "vital") || Boolean(row, "dismembered") || Number(row, "skin") < 60)
			{
				continue;
			}

			return index;
		}

		return -1;
	}

	/// <summary>
	/// Releases the syringe and waits for the host's own "[MedicalOps] started operation {id}" line.
	/// A created item reaches the host's item table with the carried-inventory report, so the first
	/// release can be refused with "Item not found" before that report lands (measured 2026-11-18:
	/// the refusal named the instance and the next attempt started the operation). The row retries
	/// the same player gesture instead of staging the start itself.
	/// </summary>
	private static async Task InjectAsync(CaseContext context, string item, int limb, CancellationToken cancellationToken)
	{
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		const string prefix = "[MedicalOps] started operation ";
		for (var attempt = 0; attempt < 5; attempt++)
		{
			var released = await context.RecipeAsync("remote-medical-release", cancellationToken, ("item", item), ("limb", Text(limb))).ConfigureAwait(false);
			context.Read(item + " release-" + Text(attempt), released);
			Require(Boolean(released, "ok"), "the release of the syringe answered not-ok: " + Raw(released));

			var line = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, prefix, TimeSpan.FromSeconds(8), cancellationToken);
			if (line is null)
			{
				continue;
			}

			var start = line.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
			var end = line.IndexOf(':', start);
			Require(end > start && line.Contains($"item {item} (id ", StringComparison.Ordinal), "unexpected medical operation: " + line);
			var operation = ulong.Parse(line[start..end], CultureInfo.InvariantCulture);
			var injected = await context.RecipeAsync("medical-inject", cancellationToken,
				("op", Text(operation)), ("ml", item == "syringe" ? "10" : "0.5"), ("count", item == "syringe" ? "2" : "40"));
			context.Read(item + " dose", injected);
			Require(Boolean(injected, "ok") && Number(injected, "total") == 20, "could not drive the dose: " + Raw(injected));
			var committed = await AcceptanceLog.WaitAsync(context.HostLogPath, mark,
				$"[MedicalOps] operation {operation} ended with ", TimeSpan.FromSeconds(10), cancellationToken);
			Require(committed?.Replace(',', '.').Contains("ended with 20.00 ml committed", StringComparison.Ordinal) == true,
				"the host did not commit all increments: " + committed);
			context.Note(item + " host commit " + committed);
			return;
		}

		throw new AssertionException("the release did not start a medical operation for " + item);
	}

	/// <summary>The host's roster names the member the suite joined.</summary>
	private static async Task<string> SingleMemberAsync(CaseContext context, CancellationToken cancellationToken)
	{
		for (var attempt = 0; attempt < 20; attempt++)
		{
			cancellationToken.ThrowIfCancellationRequested();
			var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
			var ids = members.Where(id => !string.IsNullOrEmpty(id)).ToList();
			if (ids.Count == 1)
			{
				return ids[0];
			}

			await Task.Delay(250, cancellationToken).ConfigureAwait(false);
		}

		throw new InvalidOperationException("the host's roster does not name exactly one member");
	}

	private static IEnumerable<JsonElement> LimbRows(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("limbs", out var limbs) && limbs.ValueKind == JsonValueKind.Array
			? limbs.EnumerateArray()
			: [];

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var propertyValue) && propertyValue.ValueKind == JsonValueKind.Number
			? propertyValue.GetDouble()
			: double.NaN;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var propertyValue) && propertyValue.ValueKind == JsonValueKind.True;

	private static string Text(ulong value) => value.ToString(CultureInfo.InvariantCulture);

	private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

	private static string NumberText(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "(no answer)";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
