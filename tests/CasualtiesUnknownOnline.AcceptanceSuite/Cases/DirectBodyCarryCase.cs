using System.Diagnostics;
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
			await CheckDirectionAsync(context, riderIsMember: true, cancellationToken).ConfigureAwait(false);
			await StopAsync(context, cancellationToken).ConfigureAwait(false);
			await CheckDirectionAsync(context, riderIsMember: false, cancellationToken).ConfigureAwait(false);
			await CheckRescueAsync(context, memberCarries: true, cancellationToken).ConfigureAwait(false);
			await CheckRescueAsync(context, memberCarries: false, cancellationToken).ConfigureAwait(false);
			await CheckAutomaticReleaseAsync(context, disconnect: false, cancellationToken).ConfigureAwait(false);
			await CheckAutomaticReleaseAsync(context, disconnect: true, cancellationToken).ConfigureAwait(false);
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
		await PlacePairAsync(context, token).ConfigureAwait(false);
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
		await BodyDetail.CaptureAsync(context, label + "-idle", null, token).ConfigureAwait(false);
		await BodyMovement.FaceAndWalkAsync(context, !riderIsMember, true, label + "-walk", true, token, shortStep: true).ConfigureAwait(false);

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

		await BodyMovement.FaceAndWalkAsync(context, !riderIsMember, false, label + "-turn", true, token, shortStep: true).ConfigureAwait(false);
		await BodyMovement.JumpAsync(context, !riderIsMember, label + "-jump", token).ConfigureAwait(false);
		var released = BodyDetail.Enabled
			? await CheckFlightReleaseAsync(context, riderIsMember, label, token).ConfigureAwait(false)
			: await ReleaseAsync(context, token).ConfigureAwait(false);
		context.Read(label + " released relation host", released.HostRead);
		context.Read(label + " released relation member", released.MemberRead);
		Require(released.HostRead.GetProperty("localCarries").GetString() == "0"
			&& released.MemberRead.GetProperty("localCarriedBy").GetString() == "0",
			label + " did not clear both relation sides after release: " + Raw(released.HostRead) + "; " + Raw(released.MemberRead));
	}

	private static async Task CheckRescueAsync(CaseContext context, bool memberCarries, CancellationToken token)
	{
		var rider = memberCarries ? context.Session.HostUrl : context.Session.MemberUrl;
		var carrier = memberCarries ? context.Session.MemberUrl : context.Session.HostUrl;
		var label = memberCarries ? "member rescues host" : "host rescues member";
		Task<JsonElement?> Observe(string mode) => context.Session.RecipeAtAsync(carrier, "rider-motion",
			new Dictionary<string, string> { ["mode"] = mode }, token);

		await PlacePairAsync(context, token).ConfigureAwait(false);
		var mounted = await context.Session.RecipeAtAsync(rider, "carry-start",
			new Dictionary<string, string> { ["mode"] = "piggyback", ["target"] = "auto" }, token).ConfigureAwait(false);
		Require(Boolean(mounted, "ok"), label + " could not start a ride");
		await WaitRelationAsync(context, true, token).ConfigureAwait(false);
		var injury = await context.Session.RecipeAtAsync(rider, "body-force", new Dictionary<string, string>
		{
			["sleep"] = "0",
			["consciousness"] = "0",
			["brainHealth"] = "24",
			["energy"] = "0",
			["badSleepAmount"] = "-1",
			["idleTime"] = "-1",
			["intelligence"] = "-1",
			["strength"] = "-1",
			["heartRate"] = "-1",
			["bloodPressure"] = "-1",
			["bloodOxygen"] = "-1",
		}, token).ConfigureAwait(false);
		Require(Boolean(injury, "alive") && !Boolean(injury, "conscious"), label + " missing injury");
		var timer = Stopwatch.StartNew();
		RelationRead pair;
		do
		{
			pair = await WaitRelationAsync(context, true, token).ConfigureAwait(false);
		}
		while (!Boolean(pair.RiderClone, "ragdollPoseActive") && timer.Elapsed < TimeSpan.FromSeconds(6));

		Require(Boolean(pair.RiderClone, "ragdollPoseActive"), label + " missing unconscious pose: " + Raw(pair));
		var stop = await context.Session.RecipeAtAsync(rider, "carry-stop",
			new Dictionary<string, string> { ["target"] = "auto" }, token).ConfigureAwait(false);
		Require(Boolean(stop, "ok"), label + " missing stale dismount request");
		Require(Boolean(await Observe("rescue").ConfigureAwait(false), "ok"), label + " no observer");
		await BodyMovement.FaceAndWalkAsync(context, memberCarries, true, label + " walk", true, token, shortStep: true).ConfigureAwait(false);
		await BodyMovement.FaceAndWalkAsync(context, memberCarries, false, label + " turn", true, token, shortStep: true).ConfigureAwait(false);
		await BodyMovement.JumpAsync(context, memberCarries, label + " jump", token).ConfigureAwait(false);
		var frame = await Observe("stop").ConfigureAwait(false);
		context.Read(label + " rendered limbs", frame);
		Require(Number(frame, "exactFrames") > 0 && Number(frame, "maxOffsetError") < 0.05,
			label + " limbs did not follow the carrier: " + Raw(frame));
		pair = await WaitRelationAsync(context, true, token).ConfigureAwait(false);
		Require(!Boolean(pair.Rider.GetProperty("localBody"), "conscious"), label + " unexpectedly woke");
		await context.Session.ActionAsync(context.Session.HostUrl, "console", token, ("-Text", "/heal @a")).ConfigureAwait(false);
		var ready = await context.Session.WaitUntilAsync(rider, state =>
			state.GetProperty("controls").EnumerateArray().Any(x => x.GetString() == "riding.get_down"),
			TimeSpan.FromSeconds(6), token).ConfigureAwait(false);
		context.Read(label + " recovered", ready);
		await context.Session.ActionAsync(rider, "click", token, ("-Control", "riding.get_down")).ConfigureAwait(false);
		await WaitRelationAsync(context, false, token).ConfigureAwait(false);
	}

	internal static async Task<RelationRead> ReleaseAsync(CaseContext context, CancellationToken token)
	{
		await StopAsync(context, token).ConfigureAwait(false);
		return await WaitRelationAsync(context, expected: false, token).ConfigureAwait(false);
	}

	private static async Task<RelationRead> CheckFlightReleaseAsync(CaseContext context, bool riderIsMember,
		string label, CancellationToken token)
	{
		var target = riderIsMember ? context.MemberId.ToString() : "@s";
		async Task CollisionAsync(bool flying, bool riding, CancellationToken cancellation)
		{
			var command = "/noclip " + target + (flying ? " on" : " off");
			var answer = await context.Session.ActionAsync(context.Session.HostUrl, "console", cancellation,
				("-Text", command)).ConfigureAwait(false);
			Require(Boolean(answer, "applied"), command + " was refused: " + Raw(answer));
			var body = await BodyMovement.WaitAsync(context, riderIsMember, command,
				state => Boolean(state, "noClip") == flying && Boolean(state, "simulated") == (!riding && !flying)
					&& Boolean(state, "alive"), cancellation).ConfigureAwait(false);
			context.Read(label + (riding ? " mounted " : " released ") + command, body);
		}

		try
		{
			await CollisionAsync(true, true, token).ConfigureAwait(false);
			if (!riderIsMember)
			{
				await CollisionAsync(false, true, token).ConfigureAwait(false);
				await CollisionAsync(true, true, token).ConfigureAwait(false);
			}

			var released = riderIsMember
				? await DropOnFallAsync(context, token).ConfigureAwait(false)
				: await ReleaseAsync(context, token).ConfigureAwait(false);
			var flight = await BodyMovement.WaitAsync(context, riderIsMember, "released rider still flying",
				state => Boolean(state, "alive") && Boolean(state, "noClip") && !Boolean(state, "simulated"), token).ConfigureAwait(false);
			context.Read(label + " independent flight", flight);
			return released;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			await CollisionAsync(false, false, cleanup.Token).ConfigureAwait(false);
		}
	}

	private static async Task<RelationRead> DropOnFallAsync(CaseContext context, CancellationToken token)
	{
		var carrier = context.Session.HostUrl;
		try
		{
			await BodyMovement.KeyAsync(context, carrier, "ragdoll", "down", token).ConfigureAwait(false);
			var released = await WaitRelationAsync(context, expected: false, token).ConfigureAwait(false);
			var body = released.HostRead.GetProperty("localBody");
			Require(Boolean(body, "alive") && Boolean(body, "conscious") && !Boolean(body, "standing"),
				"the carrier did not release in a conscious ragdoll: " + Raw(body));
			return released;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await BodyMovement.KeyAsync(context, carrier, "ragdoll", "up", cleanup.Token).ConfigureAwait(false);
		}
	}

	internal static async Task PlacePairAsync(CaseContext context, CancellationToken token)
	{
		await Task.WhenAll(BodyMovement.PlaceAsync(context, false, token),
			BodyMovement.PlaceAsync(context, true, token)).ConfigureAwait(false);
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(
			"the carry floor", token, allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
	}

	private static async Task CheckAutomaticReleaseAsync(CaseContext context, bool disconnect, CancellationToken token)
	{
		var reason = disconnect ? "disconnect" : "death";
		await PlacePairAsync(context, token).ConfigureAwait(false);
		var started = await context.RecipeAsync("carry-start", token, ("mode", "piggyback"), ("target", "auto")).ConfigureAwait(false);
		Require(Boolean(started, "ok"), reason + " mount refused: " + Raw(started));
		var attached = await WaitRelationAsync(context, expected: true, token).ConfigureAwait(false);
		Require(HasMount(attached.HostRead), "the host did not mount the member");
		context.Read(reason + " mounted", attached.HostRead);
		if (disconnect)
		{
			await context.Session.LeaveMemberSessionAndWorldAsync(token).ConfigureAwait(false);
			var remaining = await context.Session.WaitForMemberRemovedAsync(context.MemberId, token).ConfigureAwait(false);
			Require(remaining is { Length: 0 }, "host still sees the disconnected carrier");
		}
		else
		{
			var fatal = await context.MemberRecipeAsync("body-force", token, ("sleep", "-1"),
				("consciousness", "0"), ("brainHealth", "0"), ("energy", "-1"), ("badSleepAmount", "-1"),
				("idleTime", "-1"), ("intelligence", "-1"), ("heartRate", "-1"), ("bloodPressure", "-1"),
				("bloodOxygen", "-1"), ("strength", "-1")).ConfigureAwait(false);
			Require(Boolean(fatal, "ok") && !Boolean(fatal, "alive"), "member survived the fatal fixture: " + Raw(fatal));
			context.Read("dead carrier", fatal);
			var detached = await WaitRelationAsync(context, expected: false, token).ConfigureAwait(false);
			context.Read("dead carrier released", detached.MemberRead);
		}

		var released = await context.RecipeAsync("carry-read", token).ConfigureAwait(false)
			?? throw new AssertionException("no host after " + reason);
		context.Read(reason + " released", released);
		Require(released.GetProperty("localCarries").GetString() == "0"
			&& released.GetProperty("localCarriedBy").GetString() == "0"
			&& released.GetProperty("localDriverCarrier").GetString() == "0"
			&& Boolean(released.GetProperty("localBody"), "alive"), "rider stayed attached or died: " + Raw(released));
		await BodyMovement.FaceAndWalkAsync(context, false, true, reason + "-control", null, token, shortStep: true).ConfigureAwait(false);
		if (disconnect)
		{
			context.Note(await context.Session.EnsureMemberAsync(token).ConfigureAwait(false));
			await context.WaitForMemberBodyAsync(token).ConfigureAwait(false);
		}
		else
		{
			var healed = await context.Session.ActionAsync(context.Session.HostUrl, "console", token, ("-Text", "/heal @a")).ConfigureAwait(false);
			Require(Boolean(healed, "applied"), "the carrier could not be revived");
		}

		var final = await WaitRelationAsync(context, expected: false, token).ConfigureAwait(false);
		context.Read(reason + " restored member", final.MemberRead);
	}

	private static bool HasMount(JsonElement rider)
	{
		var carrier = rider.GetProperty("localCarriedBy").GetString();
		return carrier != "0" && rider.GetProperty("localDriverCarrier").GetString() == carrier;
	}

	internal static async Task StopAsync(CaseContext context, CancellationToken token)
	{
		await context.Session.RecipeAtAsync(context.Session.HostUrl, "carry-stop",
			new Dictionary<string, string>(StringComparer.Ordinal) { ["target"] = "auto" }, token).ConfigureAwait(false);
		await context.Session.RecipeAtAsync(context.Session.MemberUrl, "carry-stop",
			new Dictionary<string, string>(StringComparer.Ordinal) { ["target"] = "auto" }, token).ConfigureAwait(false);
	}

	internal static async Task<RelationRead> WaitRelationAsync(CaseContext context, bool expected, CancellationToken token)
	{
		RelationRead last = new(default, default, null, default, default);
		var deadline = Stopwatch.StartNew();
		do
		{
			var pair = await Task.WhenAll(
				context.RecipeAsync("carry-read", token),
				context.MemberRecipeAsync("carry-read", token)).ConfigureAwait(false);
			var hostRead = pair[0] ?? throw new AssertionException("host carry-read returned no reading");
			var memberRead = pair[1] ?? throw new AssertionException("member carry-read returned no reading");
			var carrier = hostRead.GetProperty("localCarries").GetString() != "0" ? hostRead : memberRead;
			var rider = hostRead.GetProperty("localCarriedBy").GetString() != "0" ? hostRead : memberRead;
			if (MatchesRelation(hostRead, memberRead, expected) && (!expected || HasMount(rider)))
			{
				var riderClone = carrier.GetProperty("clones").EnumerateArray()
					.FirstOrDefault(clone => Boolean(clone, "isCarriedRider"));
				return new RelationRead(carrier, rider, riderClone, hostRead, memberRead);
			}
			last = new RelationRead(hostRead, memberRead, null, hostRead, memberRead);
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(6));

		throw new AssertionException("carry relation did not converge: " + Raw(last.HostRead) + "; " + Raw(last.MemberRead));
	}

	internal static bool MatchesRelation(JsonElement host, JsonElement member, bool expected)
	{
		var hostCarries = host.GetProperty("localCarries").GetString();
		var guestCarries = member.GetProperty("localCarries").GetString();
		var hostRides = host.GetProperty("localCarriedBy").GetString();
		var guestRides = member.GetProperty("localCarriedBy").GetString();
		if (!expected)
		{
			return hostCarries == "0" && guestCarries == "0" && hostRides == "0" && guestRides == "0"
				&& host.GetProperty("localDriverCarrier").GetString() == "0"
				&& member.GetProperty("localDriverCarrier").GetString() == "0";
		}

		var hostId = host.GetProperty("local").GetString();
		var guestId = member.GetProperty("local").GetString();
		return (hostCarries == guestId && guestRides == hostId && hostRides == "0" && guestCarries == "0")
			|| (guestCarries == hostId && hostRides == guestId && guestRides == "0" && hostCarries == "0");
	}

	internal readonly record struct RelationRead(JsonElement Carrier, JsonElement Rider, JsonElement? RiderClone, JsonElement HostRead, JsonElement MemberRead)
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
