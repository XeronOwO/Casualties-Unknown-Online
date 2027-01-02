using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Each living body completes its own native Blue Heart before one shared cargo descent.</summary>
internal sealed class CargoPodCase : AcceptanceCase
{
	public override string Name => "cargo-pod";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await LayerStaging.LeaveEndingLabAsync(context, cancellationToken).ConfigureAwait(false);
		await WaitForPairAsync(context, depth: null, cancellationToken).ConfigureAwait(false);
		var descent = await context.RecipeAsync("stage-layer-descent", cancellationToken, ("depth", "8")).ConfigureAwait(false);
		Require(Flag(descent, "ok"), "the native descent into depth 9 did not start: " + descent);
		await WaitForPairAsync(context, depth: 9, cancellationToken).ConfigureAwait(false);

		var bodies = await ReadNativeHeartsAsync(context, cancellationToken).ConfigureAwait(false);
		var descended = false;
		try
		{
			await RunCargoDescentAsync(context, bodies, cancellationToken).ConfigureAwait(false);
			descended = true;
		}
		finally
		{
			var released = await ReleaseBodiesAsync(context, bodies).ConfigureAwait(false);
			Require(!descended || released, "the cargo fixture could not release both bodies' physics");
		}

		var slots = await context.MemberRecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		Require(Flag(slots, "ok") && Number(slots, "slots") > 0, "the guest's carried slots were not readable: " + slots);
		var cleared = await context.MemberRecipeAsync("clear-carried", cancellationToken, ("slots", Value(slots, "slots").GetRawText())).ConfigureAwait(false);
		Require(Flag(cleared, "ok"), "the guest's test inventory could not be cleared: " + cleared);
		await ContinueWithCargoAsync(context, cancellationToken).ConfigureAwait(false);
		await ReconnectWithCargoAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private const string Accepted = "[CargoPod] every living member has cargo; accepted one shared descent.";

	private static async Task<(int Host, int Guest)> ReadNativeHeartsAsync(CaseContext context, CancellationToken token)
	{
		return (await ReadAsync(false).ConfigureAwait(false), await ReadAsync(true).ConfigureAwait(false));

		async Task<int> ReadAsync(bool member)
		{
			var label = member ? "guest" : "host";
			var heart = await WaitAsync(() => Heart(context, member, "read", 0, token), FreshHeart, token, seconds: 8).ConfigureAwait(false);
			context.Read(label + " fresh non-endless Heart", heart);
			Require(FreshHeart(heart), label + " did not have a fresh local non-endless Heart: " + heart);
			return Value(heart, "bodyInstance").GetInt32();
		}
	}

	private static async Task RunCargoDescentAsync(CaseContext context, (int Host, int Guest) bodies, CancellationToken token)
	{
		await ParkAtHeartAsync(context, false, bodies.Host, token).ConfigureAwait(false);
		await ParkAtHeartAsync(context, true, bodies.Guest, token).ConfigureAwait(false);
		await WatchImplantationAsync(context, true, bodies.Guest, token).ConfigureAwait(false);
		var waiting = await Heart(context, false, "read", bodies.Host, token).ConfigureAwait(false);
		context.Read("host Heart untouched after guest implantation", waiting);
		Require(FreshHeart(waiting) && Number(waiting, "bodyInstance") == bodies.Host && Number(waiting, "distance") >= 10,
			"the guest's animation changed the host's Heart or body: " + waiting);

		var away = await Probe(context, false, "away", token).ConfigureAwait(false);
		var arrival = await Probe(context, true, "arrive", token).ConfigureAwait(false);
		var guestPod = await WaitAsync(() => Probe(context, true, "read", token),
			row => Flag(row, "ready") && Flag(row, "inRange"), token, seconds: 8).ConfigureAwait(false);
		context.Read("host away from generated pod", away);
		context.Read("guest ready at generated pod", guestPod);
		Require(Flag(arrival, "ok") && Flag(guestPod, "ready") && Flag(guestPod, "inRange") && HasCargo(guestPod),
			"the guest was not ready at the generated pod: " + arrival + " / " + guestPod);
		Require(!Flag(away, "inRange") && !Flag(away, "cargo") && SameGeneratedPod(away, guestPod),
			"could not stage the host outside the same generated pod: " + away);
		await WaitForTeamAtPodAsync(context, hostInRange: false, token).ConfigureAwait(false);
		await CheckRefusalAsync(context, away, guestPod, "every living member must be at the cargo drill pod", token).ConfigureAwait(false);

		var hostPod = await Probe(context, false, "arrive", token).ConfigureAwait(false);
		context.Read("unimplanted host at generated pod", hostPod);
		Require(Flag(hostPod, "inRange") && !Flag(hostPod, "cargo") && !Flag(hostPod, "cargoVisible") && SamePodInstance(away, hostPod),
			"the unimplanted host did not reach the same pod: " + hostPod);
		await WaitForTeamAtPodAsync(context, hostInRange: true, token).ConfigureAwait(false);
		await CheckRefusalAsync(context, hostPod, guestPod, "every living member must finish the Blue Heart implantation", token).ConfigureAwait(false);

		await WatchImplantationAsync(context, false, bodies.Host, token).ConfigureAwait(false);
		hostPod = await Probe(context, false, "arrive", token).ConfigureAwait(false);
		context.Read("implanted host returns to generated pod", hostPod);
		Require(Flag(hostPod, "inRange") && HasCargo(hostPod) && SamePodInstance(away, hostPod) && SameGeneratedPod(hostPod, guestPod),
			"the implanted host did not return to the same pod: " + hostPod);
		await WaitForTeamAtPodAsync(context, hostInRange: true, token).ConfigureAwait(false);

		var hostItems = await ReadSlotsAsync(false, "before descent").ConfigureAwait(false);
		var guestItems = await ReadSlotsAsync(true, "before descent").ConfigureAwait(false);
		var acceptedBefore = await ReadLogCountAsync(context, context.Session.HostUrl, Accepted, token).ConfigureAwait(false);
		var startMark = AcceptanceLog.Mark(context.HostLogPath);
		var used = await Probe(context, true, "use-twice", token).ConfigureAwait(false);
		AssertStillAtPod(used, guestPod, "guest's duplicate use");
		Require(Flag(used, "inRange") && HasCargo(used), "the guest left its prepared position before the retry: " + used);
		var accepted = await AcceptanceLog.WaitAsync(context.HostLogPath, startMark, Accepted, TimeSpan.FromSeconds(12), token).ConfigureAwait(false);
		Require(accepted is not null, "the host did not accept the retry after both native implantations");
		context.Note(accepted!);
		await WaitForPairAsync(context, depth: 10, token).ConfigureAwait(false);
		var (host, guest) = await CheckCargoAsync(context, "cargo descent", token).ConfigureAwait(false);
		Require(Number(host, "bodyInstance") == bodies.Host && Number(guest, "bodyInstance") == bodies.Guest,
			"the shared descent replaced a living player's body");
		Require(await ReadSlotsAsync(false, "after descent").ConfigureAwait(false) == hostItems, "host slots changed during descent");
		Require(await ReadSlotsAsync(true, "after descent").ConfigureAwait(false) == guestItems, "guest slots changed during descent");
		await CheckLayerCutAsync(context, startMark, token).ConfigureAwait(false);
		var acceptedAfter = await ReadLogCountAsync(context, context.Session.HostUrl, Accepted, token).ConfigureAwait(false);
		Require(acceptedAfter == acceptedBefore + 1, $"expected one accepted cargo descent, found {acceptedAfter - acceptedBefore}");

		async Task<string> ReadSlotsAsync(bool member, string when)
		{
			var slots = member ? await context.MemberRecipeAsync("body-items", token).ConfigureAwait(false)
				: await context.RecipeAsync("body-items", token).ConfigureAwait(false);
			context.Read((member ? "guest" : "host") + " slots " + when, slots);
			// A preceding case may have emptied the body. An empty inventory must also survive unchanged.
			Require(Flag(slots, "ok") && Number(slots, "slots") > 0 && Value(slots, "details").ValueKind == JsonValueKind.String,
				"unreadable slots: " + slots);
			return Value(slots, "details").GetString()!;
		}
	}

	private static async Task ParkAtHeartAsync(CaseContext context, bool member, int body, CancellationToken token)
	{
		var parked = await Heart(context, member, "park", body, token).ConfigureAwait(false);
		Require(FreshHeart(parked) && !Flag(parked, "simulated") && Number(parked, "distance") >= 10,
			"could not park a living cargo-free body outside the native Heart trigger: " + parked);
	}

	private static async Task WatchImplantationAsync(CaseContext context, bool member, int body, CancellationToken token)
	{
		var label = member ? "guest" : "host";
		var approach = await Heart(context, member, "approach", body, token).ConfigureAwait(false);
		Require(FreshHeart(approach) && Number(approach, "distance") is >= 0 and < 10,
			label + " could not approach its fresh Heart: " + approach);
		bool Playing(JsonElement? row) => HeartBody(row, body) && Flag(row, "heart") && Flag(row, "started")
			&& Flag(row, "movementLocked") && !Flag(row, "cargo") && !Flag(row, "cargoVisible");
		var playing = await WaitAsync(() => Heart(context, member, "read", body, token), Playing, token, seconds: 5).ConfigureAwait(false);
		context.Read(label + " native Heart animation before implantation", playing);
		Require(Playing(playing), label + " did not enter the native animation before acquiring cargo: " + playing);

		bool Implanted(JsonElement? row) => HeartBody(row, body) && HasCargo(row) && !Flag(row, "heart") && !Flag(row, "movementLocked")
			&& Number(row, "skin") <= 40 && Number(row, "pain") >= 25;
		var implanted = await WaitAsync(() => Heart(context, member, "read", body, token), Implanted, token).ConfigureAwait(false);
		context.Read(label + " native cargo and implantation wounds", implanted);
		Require(Implanted(implanted), label + " did not finish its own implantation with native wounds: " + implanted);

		// The fixture parks the root only. Never teleport it while the limbs still simulate the implantation fall.
		var upright = await WaitAsync(() => Probe(context, member, "stand", token), row => Flag(row, "standing"), token, seconds: 15).ConfigureAwait(false);
		context.Read(label + " recovered before pod placement", upright);
		Require(Flag(upright, "standing") && HasCargo(upright), label + " could not stand after implantation: " + upright);
	}

	private static async Task WaitForTeamAtPodAsync(CaseContext context, bool hostInRange, CancellationToken token)
	{
		bool TeamReady(JsonElement? row) => Flag(row, "ok") && Number(row, "living") == 2 && Flag(row, "hostInRange") == hostInRange
			&& Flag(row, "guestInRange") && Flag(row, "guestReportedCargo");
		var team = await WaitAsync(() => context.RecipeAsync("cargo-pod-team", token, ("guest", context.MemberId)),
			TeamReady, token, seconds: 12).ConfigureAwait(false);
		context.Read(hostInRange ? "host sees both living bodies at pod" : "host sees only the implanted guest at pod", team);
		Require(TeamReady(team), "the live host gate inputs did not reach the staged positions and guest cargo: " + team);
	}

	private static async Task CheckRefusalAsync(CaseContext context, JsonElement? hostPod, JsonElement? guestPod, string reason, CancellationToken token)
	{
		var retryReady = "[PodTrigger] the host refused the descent: " + reason;
		var guestUrl = context.Session.MemberUrl;
		var before = await ReadLogCountAsync(context, guestUrl, retryReady, token).ConfigureAwait(false);
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var used = await Probe(context, true, "use", token).ConfigureAwait(false);
		AssertStillAtPod(used, guestPod, reason);
		Require(Flag(used, "inRange") && Flag(used, "ready") && HasCargo(used), "the guest was not ready to send its request: " + used);
		var refusal = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "[CargoPod] " + reason, TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
		Require(refusal is not null && AcceptanceLog.Find(context.HostLogPath, mark, Accepted) is null, "the host did not refuse for the expected reason: " + reason);
		context.Note(refusal!);
		// This line is emitted by the guest after clearing the attempt; the host log alone can race the next use.
		var guestReply = await WaitAsync(() => context.MemberLogTailAsync(retryReady, 1, token),
			row => LogCount(row) == before + 1, token, seconds: 8).ConfigureAwait(false);
		Require(LogCount(guestReply) == before + 1, "the guest did not clear its refused attempt: " + guestReply);
		var host = await Probe(context, false, "read", token).ConfigureAwait(false);
		var guest = await Probe(context, true, "read", token).ConfigureAwait(false);
		context.Read("host after refusal: " + reason, host);
		context.Read("guest after refusal: " + reason, guest);
		AssertStillAtPod(host, hostPod, "host after " + reason);
		AssertStillAtPod(guest, guestPod, "guest after " + reason);
		Require(!Flag(host, "cargo") && Flag(host, "inRange") == Flag(hostPod, "inRange")
			&& Flag(guest, "inRange") && HasCargo(guest), "refusal changed the staged team: " + reason);
	}

	private static async Task<bool> ReleaseBodiesAsync(CaseContext context, (int Host, int Guest) bodies)
	{
		var host = await ReleaseAsync(false, bodies.Host).ConfigureAwait(false);
		var guest = await ReleaseAsync(true, bodies.Guest).ConfigureAwait(false);
		return host && guest;

		async Task<bool> ReleaseAsync(bool member, int body)
		{
			var label = member ? "guest" : "host";
			using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			try
			{
				var released = await Heart(context, member, "release", body, deadline.Token).ConfigureAwait(false);
				context.Read(label + " physics released", released);
				return Flag(released, "ok") && Flag(released, "simulated");
			}
			catch (Exception error)
			{
				context.Note(label + " fixture cleanup failed: " + error.Message);
				return false;
			}
		}
	}

	private static async Task ContinueWithCargoAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var memberId = context.MemberId;
		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, memberId, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(memberId, cancellationToken).ConfigureAwait(false));
		await WaitForPairAsync(context, depth: 10, cancellationToken).ConfigureAwait(false);

		await CheckCargoAsync(context, "Continue", cancellationToken).ConfigureAwait(false);
		await CheckEmptyGuestInventoryAsync(context, "before rejoin", cancellationToken).ConfigureAwait(false);
	}

	private static async Task ReconnectWithCargoAsync(CaseContext context, CancellationToken cancellationToken)
	{
		Task<JsonElement> HostState() => context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken);
		var hostBefore = await HostState().ConfigureAwait(false);
		var runId = Value(hostBefore, "runId").GetUInt64();
		Require(runId != 0, "the host did not have an active run before the reconnect");

		await context.Session.ActionAsync(context.Session.MemberUrl, "leave-world-intent", cancellationToken).ConfigureAwait(false);
		await context.Session.ClearMemberSessionAsync(cancellationToken).ConfigureAwait(false);
		var departed = await context.Session.ActionAsync(context.Session.MemberUrl, "state", cancellationToken).ConfigureAwait(false);
		Require(!Flag(departed, "active") && !Flag(departed, "inWorld"), "the guest never left its session: " + departed);
		context.Note(await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false));
		await WaitForPairAsync(context, depth: 10, cancellationToken).ConfigureAwait(false);
		var hostAfter = await HostState().ConfigureAwait(false);
		Require(Value(hostAfter, "runId").GetUInt64() == runId, "the host started a different run during the reconnect");
		await CheckCargoAsync(context, "IP reconnect", cancellationToken).ConfigureAwait(false);
		await CheckEmptyGuestInventoryAsync(context, "after rejoin", cancellationToken).ConfigureAwait(false);
	}

	private static async Task<(JsonElement? Host, JsonElement? Guest)> CheckCargoAsync(CaseContext context, string transition, CancellationToken token)
	{
		return (await ReadAsync(false).ConfigureAwait(false), await ReadAsync(true).ConfigureAwait(false));

		async Task<JsonElement?> ReadAsync(bool member)
		{
			var label = (member ? "guest" : "host") + " after " + transition;
			bool CargoAtDepthTen(JsonElement? row) => HasCargo(row) && Number(row, "depth") == 10 && !Flag(row, "regenerating")
				&& Flag(row, "remoteCargo") && Flag(row, "remoteCargoVisible");
			var cargo = await WaitAsync(() => Probe(context, member, "read", token), CargoAtDepthTen, token).ConfigureAwait(false);
			context.Read(label, cargo);
			Require(CargoAtDepthTen(cargo), label + " did not display cargo on both bodies: " + cargo);
			return cargo;
		}
	}

	private static async Task CheckEmptyGuestInventoryAsync(CaseContext context, string transition, CancellationToken token)
	{
		var inventory = await context.MemberRecipeAsync("body-items", token).ConfigureAwait(false);
		context.Read("guest's carried slots " + transition, inventory);
		Require(Flag(inventory, "ok") && Number(inventory, "slots") > 0 && Number(inventory, "filled") == 0,
			"the guest must keep cargo without any carried-slot inventory " + transition + ": " + inventory);
	}

	private static bool HeartBody(JsonElement? row, int body) => Flag(row, "ok") && Flag(row, "alive") && !Flag(row, "endless")
		&& Number(row, "depth") == 9 && Number(row, "bodyInstance") == body;

	private static bool FreshHeart(JsonElement? row) => Flag(row, "ok") && Flag(row, "alive") && Number(row, "depth") == 9
		&& Flag(row, "heart") && !Flag(row, "started") && !Flag(row, "movementLocked") && !Flag(row, "endless")
		&& !Flag(row, "cargo") && !Flag(row, "cargoVisible");

	private static bool HasCargo(JsonElement? row) => Flag(row, "ok") && Flag(row, "alive") && Flag(row, "cargo") && Flag(row, "cargoVisible");

	private static bool SamePodInstance(JsonElement? before, JsonElement? after) => Flag(before, "ok") && Flag(after, "ok")
		&& Number(before, "podInstance") != 0 && Number(after, "podInstance") == Number(before, "podInstance")
		&& Number(after, "bodyInstance") == Number(before, "bodyInstance");

	private static bool SameGeneratedPod(JsonElement? host, JsonElement? guest) => Flag(host, "ok") && Flag(guest, "ok")
		&& Number(host, "depth") == 9 && Number(guest, "depth") == 9 && Number(host, "radius") > 0
		&& Number(guest, "radius") == Number(host, "radius") &&
		Math.Pow(Number(host, "podX") - Number(guest, "podX"), 2) + Math.Pow(Number(host, "podY") - Number(guest, "podY"), 2) < 0.25;

	private static void AssertStillAtPod(JsonElement? state, JsonElement? pod, string label) =>
		Require(SamePodInstance(pod, state) && Flag(state, "alive") && Number(state, "depth") == 9
			&& !Flag(state, "started") && !Flag(state, "regenerating"), label + " left the living body or pod changed: " + state);

	private static async Task<int> ReadLogCountAsync(CaseContext context, string url, string match, CancellationToken token)
	{
		var log = await context.Session.LogTailAsync(url, match, 1, token).ConfigureAwait(false);
		var count = LogCount(log);
		Require(count >= 0, "could not read the client log for " + match + ": " + log);
		return count;
	}

	private static int LogCount(JsonElement? row) => Value(row, "ok").ToString() == "true"
		&& int.TryParse(Value(row, "count").ToString(), out var count) ? count : -1;

	private static Task<JsonElement?> Heart(CaseContext context, bool member, string mode, int body, CancellationToken token) =>
		ReadLocal(context, member, "cargo-blue-heart", token, ("mode", mode), ("bodyInstance", body.ToString(CultureInfo.InvariantCulture)));

	private static Task<JsonElement?> Probe(CaseContext context, bool member, string mode, CancellationToken token) =>
		ReadLocal(context, member, "cargo-pod", token, ("mode", mode));

	private static Task<JsonElement?> ReadLocal(CaseContext context, bool member, string recipe, CancellationToken token, params (string Key, string Value)[] args) =>
		member ? context.MemberRecipeAsync(recipe, token, args) : context.RecipeAsync(recipe, token, args);

	private static Task WaitForPairAsync(CaseContext context, int? depth, CancellationToken token) =>
		Task.WhenAll(WaitForClientAsync(context, false, depth, token), WaitForClientAsync(context, true, depth, token));

	private static async Task WaitForClientAsync(CaseContext context, bool member, int? depth, CancellationToken token)
	{
		Task<JsonElement?> Read() => member ? context.MemberRecipeAsync("layer-state", token) : context.RecipeAsync("layer-state", token);
		bool Settled(JsonElement? row) => Flag(row, "worldExists") && !Flag(row, "generating") && !Flag(row, "regenerating")
			&& (depth is null || Number(row, "biomeDepth") == depth);
		var layer = await WaitAsync(Read, Settled, token).ConfigureAwait(false);
		var label = member ? "guest" : "host";
		Require(Settled(layer), label + " did not finish generation: " + layer);
		var state = await context.Session.WaitUntilAsync(member ? context.Session.MemberUrl : context.Session.HostUrl,
			row => Flag(row, "sessionInWorld") && !Flag(row, "gateWaiting"), TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
		Require(Flag(state, "sessionInWorld") && !Flag(state, "gateWaiting"), label + " did not reach gameplay: " + state);
	}

	private static async Task CheckLayerCutAsync(CaseContext context, long mark, CancellationToken token)
	{
		var cut = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "Cut LayerAdvance committed", TimeSpan.FromSeconds(12), token).ConfigureAwait(false);
		Require(cut is not null, "the shared descent did not write its layer-end cut");
		const string prefix = "backup ";
		var from = cut!.IndexOf(prefix, StringComparison.Ordinal);
		var end = cut.IndexOf(';', Math.Max(0, from));
		Require(from >= 0 && end > from, "the layer cut did not name its backup");
		using var archive = ZipFile.OpenRead(context.ResolveHostSavePath(cut[(from + prefix.Length)..end]));
		using var manifest = JsonDocument.Parse(archive.GetEntry("manifest.json")!.Open());
		Require(Number(manifest.RootElement, "biomeDepth") == 10, "the layer-end archive recorded a different depth");
		context.Note("the layer-end archive recorded depth 10");
	}

	private static async Task<JsonElement?> WaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, CancellationToken token, int seconds = 35)
	{
		var budget = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		JsonElement? row;
		do
		{
			row = await read().ConfigureAwait(false);
		} while (!ready(row) && budget.Elapsed < TimeSpan.FromSeconds(seconds) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		return row;
	}

	private static bool Flag(JsonElement? row, string key) => Value(row, key).ValueKind == JsonValueKind.True;
	private static double Number(JsonElement? row, string key) => Value(row, key) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : double.NaN;
	private static JsonElement Value(JsonElement? row, string key) => row is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(key, out var value) ? value : default;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
