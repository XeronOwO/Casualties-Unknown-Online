using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Bounds both piggyback directions and the live carrier movement path for report 11b.</summary>
internal sealed class DirectBodyCarryCase : AcceptanceCase
{
	public override string Name => "direct-body-carry";

	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await StopAsync(context, cancellationToken).ConfigureAwait(false);
			await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellationToken,
				("-Text", "/heal @a")).ConfigureAwait(false);
			context.Note(await context.Session.BringTheMemberBesideTheHostAsync(
				"direct body carry", cancellationToken, allowCloseWithoutSight: false, requireMemberSight: true)
				.ConfigureAwait(false));

			await CheckDirectionAsync(context, riderIsMember: true, cancellationToken).ConfigureAwait(false);
			await StopAsync(context, cancellationToken).ConfigureAwait(false);
			await CheckDirectionAsync(context, riderIsMember: false, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			try
			{
				await StopAsync(context, CancellationToken.None).ConfigureAwait(false);
			}
			catch (Exception error)
			{
				context.Note("direct body carry cleanup failed: " + error.Message);
			}
		}
	}

	private static async Task CheckDirectionAsync(CaseContext context, bool riderIsMember, CancellationToken token)
	{
		var rider = riderIsMember ? context.Session.MemberUrl : context.Session.HostUrl;
		var carrier = riderIsMember ? context.Session.HostUrl : context.Session.MemberUrl;
		var label = riderIsMember ? "host-carrier" : "member-carrier";
		var started = await context.Session.RecipeAtAsync(rider, "carry-start",
			new Dictionary<string, string>(StringComparer.Ordinal) { ["mode"] = "piggyback", ["target"] = "auto" }, token)
			.ConfigureAwait(false);
		Require(Boolean(started, "ok"), label + " piggyback request was refused: " + Raw(started));

		var before = await WaitRelationAsync(context, expected: true, token).ConfigureAwait(false);
		context.Read(label + " relation host", before.HostRead);
		context.Read(label + " relation member", before.MemberRead);
		var carrierBefore = await context.Session.RecipeAtAsync(carrier, "body-motion", new Dictionary<string, string>(), token)
			.ConfigureAwait(false);
		var startX = Number(carrierBefore, "posX");
		for (var step = 0; step < 8; step++)
		{
			var drive = await context.Session.RecipeAtAsync(carrier, "move-drive", new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["x"] = "1",
				["y"] = "0",
				["speed"] = "2.5",
				["crouch"] = "0",
				["facing"] = "1",
				["mode"] = "slide",
			}, token).ConfigureAwait(false);
			await Task.Delay(TimeSpan.FromMilliseconds(80), token).ConfigureAwait(false);
		}

		var after = await WaitRelationAsync(context, expected: true, token).ConfigureAwait(false);
		context.Read(label + " relation after movement host", after.HostRead);
		context.Read(label + " relation after movement member", after.MemberRead);
		var carrierAfter = after.Carrier.GetProperty("localBody");
		var riderAfter = after.Rider.GetProperty("localBody");
		Require(Number(carrierAfter, "positionX") is { } carrierX && Math.Abs(carrierX - startX) > 0.5,
			label + " carrier did not move through the native drive: before=" + Raw(carrierBefore) + "; after=" + Raw(carrierAfter));
		Require(after.RiderClone is { } clone && Boolean(clone, "isCarriedRider") && Boolean(clone, "pinnedToLocalCarrier"),
			label + " rider clone was not marked and pinned to the local carrier: " + Raw(after.Rider));
		Require(Boolean(riderAfter, "alive") && Boolean(carrierAfter, "alive"),
			label + " left a participant dead during ordinary piggyback movement: " + Raw(after.Rider) + "; " + Raw(after.Carrier));

		await StopAsync(context, token).ConfigureAwait(false);
		var released = await WaitRelationAsync(context, expected: false, token).ConfigureAwait(false);
		context.Read(label + " released relation host", released.HostRead);
		context.Read(label + " released relation member", released.MemberRead);
		Require(released.HostRead.GetProperty("localCarries").GetString() == "0"
			&& released.MemberRead.GetProperty("localCarriedBy").GetString() == "0",
			label + " did not clear both relation sides after release: " + Raw(released.HostRead) + "; " + Raw(released.MemberRead));
	}

	private static async Task StopAsync(CaseContext context, CancellationToken token)
	{
		await context.Session.RecipeAtAsync(context.Session.HostUrl, "carry-stop",
			new Dictionary<string, string>(StringComparer.Ordinal) { ["target"] = "auto" }, token).ConfigureAwait(false);
		await context.Session.RecipeAtAsync(context.Session.MemberUrl, "carry-stop",
			new Dictionary<string, string>(StringComparer.Ordinal) { ["target"] = "auto" }, token).ConfigureAwait(false);
	}

	private static async Task<RelationRead> WaitRelationAsync(CaseContext context, bool expected, CancellationToken token)
	{
		RelationRead last = new(default, default, null, default, default);
		for (var attempt = 0; attempt < 40; attempt++)
		{
			var pair = await Task.WhenAll(
				context.RecipeAsync("carry-read", token),
				context.MemberRecipeAsync("carry-read", token)).ConfigureAwait(false);
			var hostRead = pair[0] ?? throw new AssertionException("host carry-read returned no reading");
			var memberRead = pair[1] ?? throw new AssertionException("member carry-read returned no reading");
			var carrier = hostRead.GetProperty("localCarries").GetString() != "0" ? hostRead : memberRead;
			var rider = hostRead.GetProperty("localCarriedBy").GetString() != "0" ? hostRead : memberRead;
			var active = carrier.GetProperty("localCarries").GetString() != "0"
				&& rider.GetProperty("localCarriedBy").GetString() != "0";
			if (active == expected)
			{
				var riderClone = carrier.GetProperty("clones").EnumerateArray()
					.FirstOrDefault(clone => Boolean(clone, "isCarriedRider"));
				return new RelationRead(carrier, rider, riderClone, hostRead, memberRead);
			}
			last = new RelationRead(hostRead, memberRead, null, hostRead, memberRead);
			await Task.Delay(TimeSpan.FromMilliseconds(150), token).ConfigureAwait(false);
		}
		throw new AssertionException("carry relation did not converge: " + Raw(last.HostRead) + "; " + Raw(last.MemberRead));
	}

	private readonly record struct RelationRead(JsonElement Carrier, JsonElement Rider, JsonElement? RiderClone, JsonElement HostRead, JsonElement MemberRead)
	{ }

	private static double Number(JsonElement value, string property) => value.TryGetProperty(property, out var item) && item.TryGetDouble(out var number) ? number : double.NaN;
	private static double Number(JsonElement? value, string property) => value is { } item ? Number(item, property) : double.NaN;
	private static bool Boolean(JsonElement value, string property) => value.TryGetProperty(property, out var item) && item.ValueKind == JsonValueKind.True;
	private static bool Boolean(JsonElement? value, string property) => value is { } item && Boolean(item, property);
	private static string Raw(JsonElement value) => value.GetRawText();
	private static string Raw(JsonElement? value) => value?.GetRawText() ?? "null";
	private static string Raw(RelationRead value) => Raw(value.HostRead) + "; " + Raw(value.MemberRead);

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
