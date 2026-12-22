using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Only the client that activates a life-pod shower receives its native treatment loop.</summary>
internal sealed class LifepodShowerOwnershipCase : AcceptanceCase
{
	public override string Name => "shower-body-ownership";

	public override CaseCost Cost => CaseCost.NewWorld;

	public override bool StartsOwnWorld => true;

	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		context.Note(await context.Session.StartFreshRunAsync(cancellationToken).ConfigureAwait(false));
		context.UseMember(await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
			?? throw new AssertionException("the member was not present for the shower test"));

		await CheckDirectionAsync(memberTriggers: true, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.StartFreshRunAsync(cancellationToken).ConfigureAwait(false));
		context.UseMember(await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
			?? throw new AssertionException("the member did not rejoin for the reverse shower test"));
		await CheckDirectionAsync(memberTriggers: false, cancellationToken).ConfigureAwait(false);

		async Task CheckDirectionAsync(bool memberTriggers, CancellationToken token)
		{
			var seeded = await Task.WhenAll(
				context.RecipeAsync("lifepod-treatment", token, ("mode", "seed")),
				context.MemberRecipeAsync("lifepod-treatment", token, ("mode", "seed"))).ConfigureAwait(false);
			Require(seeded.All(IsSeeded), "the controlled shower precondition is missing: " + Raw(seeded[0]) + " / " + Raw(seeded[1]));
			Require(Math.Abs(Number(seeded[0], "x") - Number(seeded[1], "x")) < 0.25
				&& Math.Abs(Number(seeded[0], "y") - Number(seeded[1], "y")) < 0.25,
				"host and member did not resolve the same shower: " + Raw(seeded[0]) + " / " + Raw(seeded[1]));

			var originUrl = memberTriggers ? context.Session.MemberUrl : context.Session.HostUrl;
			var activated = await context.Session.RecipeAtAsync(originUrl, "lifepod-treatment",
				new Dictionary<string, string>(StringComparer.Ordinal) { ["mode"] = "use" }, token).ConfigureAwait(false);
			Require(Boolean(activated, "activated") && Boolean(activated, "enabled"),
				"the subject did not run the native shower activation: " + Raw(activated));

			JsonElement? host = null;
			JsonElement? member = null;
			for (var attempt = 0; attempt < 40; attempt++)
			{
				var pair = await Task.WhenAll(
					context.RecipeAsync("lifepod-treatment", token, ("mode", "read")),
					context.MemberRecipeAsync("lifepod-treatment", token, ("mode", "read"))).ConfigureAwait(false);
				host = pair[0];
				member = pair[1];
				var subject = memberTriggers ? member : host;
				var observer = memberTriggers ? host : member;
				if (Boolean(subject, "activated") && Boolean(observer, "activated")
					&& Boolean(subject, "enabled") && !Boolean(observer, "enabled")
					&& Number(subject, "treated") > 0 && Number(observer, "treated") == 0)
				{
					break;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(150), token).ConfigureAwait(false);
			}

			var localSubject = memberTriggers ? member : host;
			var localObserver = memberTriggers ? host : member;
			var subjectBaseline = memberTriggers ? seeded[1] : seeded[0];
			context.Read((memberTriggers ? "member" : "host") + " shower subject", localSubject);
			context.Read((memberTriggers ? "host" : "member") + " shower observer", localObserver);
			Require(Boolean(localSubject, "activated") && Boolean(localSubject, "enabled")
				&& Number(localSubject, "dirtyness") < Number(subjectBaseline, "dirtyness") - 1
				&& Number(localSubject, "treated") > 0
				&& Number(localSubject, "disinfection") > 100,
				"the activating player's body did not receive the native shower treatment: " + Raw(localSubject));
			Require(Boolean(localObserver, "activated") && !Boolean(localObserver, "enabled")
				&& Math.Abs(Number(localObserver, "dirtyness") - 80) < 1
				&& Number(localObserver, "treated") == 0 && Number(localObserver, "disinfection") == 0,
				"the observer's local body was treated by the remote shower: " + Raw(localObserver));
			context.Note((memberTriggers ? "member" : "host") + " activated the shower; only that local body was cleaned and disinfected");
		}
	}

	private static bool IsSeeded(JsonElement? reading) => Boolean(reading, "ok")
		&& !Boolean(reading, "activated")
		&& Boolean(reading, "enabled")
		&& Math.Abs(Number(reading, "dirtyness") - 80) < 0.01
		&& Number(reading, "treated") == 0
		&& Number(reading, "limbs") > 0;

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.TryGetDouble(out var number) ? number : double.NaN;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
