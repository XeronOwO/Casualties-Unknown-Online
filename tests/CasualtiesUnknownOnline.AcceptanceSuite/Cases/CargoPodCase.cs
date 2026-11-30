using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>The guest's native cargo pod use waits for the team and advances the host's world once.</summary>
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

		var away = await Probe(context, member: false, "away", cancellationToken).ConfigureAwait(false);
		var unarmed = await Probe(context, member: true, "arrive", cancellationToken).ConfigureAwait(false);
		context.Read("host away", away);
		context.Read("guest unarmed", unarmed);
		Require(Flag(away, "ok") && !Flag(away, "inRange") && Flag(unarmed, "inRange") && !Flag(unarmed, "ready"),
			"the generated pod and opposite positions could not be staged");
		AssertStillAtPod(await Probe(context, true, "use", cancellationToken).ConfigureAwait(false), "unarmed guest");

		var implant = await Probe(context, true, "implant", cancellationToken).ConfigureAwait(false);
		Require(Flag(implant, "cargo") && Flag(implant, "cargoVisible"), "native cargo implantation failed");
		var armed = await WaitAsync(() => Probe(context, true, "read", cancellationToken),
			state => Flag(state, "ready") && Flag(state, "inRange"), cancellationToken).ConfigureAwait(false);
		context.Read("guest armed", armed);
		Require(Flag(armed, "ready") && Flag(armed, "inRange"), "the cargo pod did not become ready in native range");
		var hostSawRider = await WaitAsync(() => context.RecipeAsync("pod-members", cancellationToken),
			state => Value(state, "members") is { ValueKind: JsonValueKind.Array } members
				&& members.EnumerateArray().Any(member => WithinPod(member, armed)), cancellationToken).ConfigureAwait(false);
		Require(Value(hostSawRider, "members") is { ValueKind: JsonValueKind.Array } riders
			&& riders.EnumerateArray().Any(member => WithinPod(member, armed)), "the host never saw its guest beside the pod");

		var mark = AcceptanceLog.Mark(context.HostLogPath);
		AssertStillAtPod(await Probe(context, true, "use", cancellationToken).ConfigureAwait(false), "armed guest while host away");
		var refusal = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "[CargoPod] every living member", TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);
		Require(refusal is not null, "the host did not refuse the use while a living member was away");
		context.Note(refusal!);
		AssertStillAtPod(await Probe(context, false, "read", cancellationToken).ConfigureAwait(false), "host after refusal");
		AssertStillAtPod(await Probe(context, true, "read", cancellationToken).ConfigureAwait(false), "guest after refusal");

		var hostAtPod = await Probe(context, false, "arrive", cancellationToken).ConfigureAwait(false);
		Require(Flag(hostAtPod, "inRange") && !Flag(hostAtPod, "cargo"), "the cargo-free host did not reach the pod");
		var startMark = AcceptanceLog.Mark(context.HostLogPath);
		var used = await Probe(context, true, "use-twice", cancellationToken).ConfigureAwait(false);
		Require(Flag(used, "ok") && !Flag(used, "started"), "the guest committed its own cargo pod latch");
		await WaitForPairAsync(context, depth: 10, cancellationToken).ConfigureAwait(false);
		var host = await Probe(context, false, "read", cancellationToken).ConfigureAwait(false);
		var guest = await Probe(context, true, "read", cancellationToken).ConfigureAwait(false);
		context.Read("host after cargo descent", host);
		context.Read("guest after cargo descent", guest);
		Require(Flag(host, "ok") && Flag(guest, "ok") && Number(host, "depth") == 10 && Number(guest, "depth") == 10
			&& Number(host, "bodyInstance") == Number(away, "bodyInstance") && Number(guest, "bodyInstance") == Number(armed, "bodyInstance")
			&& !Flag(host, "cargo") && Flag(guest, "cargo") && Flag(guest, "cargoVisible"),
			"the clients did not preserve their own bodies and cargo during the shared descent");
		var accepted = await context.Session.LogTailAsync(context.Session.HostUrl, "[CargoPod] accepted the carrier", 4, cancellationToken).ConfigureAwait(false);
		Require(Value(accepted, "count").ToString() == "1", "expected exactly one accepted cargo descent: " + accepted);
		await CheckLayerCutAsync(context, startMark, cancellationToken).ConfigureAwait(false);
		var cleared = await context.MemberRecipeAsync("clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
		Require(Flag(cleared, "ok"), "the cargo carrier's test inventory could not be cleared: " + cleared);
		await ContinueWithCargoAsync(context, cancellationToken).ConfigureAwait(false);
		await ReconnectWithCargoAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private static async Task ContinueWithCargoAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var memberId = context.MemberId;
		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, memberId, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note(await context.Session.WaitForMemberToFollowContinueAsync(memberId, cancellationToken).ConfigureAwait(false));
		await WaitForPairAsync(context, depth: 10, cancellationToken).ConfigureAwait(false);

		await CheckCargoOwnerAsync(context, "Continue", cancellationToken).ConfigureAwait(false);
		var inventory = await context.MemberRecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		context.Read("cargo carrier's inventory before reconnect", inventory);
		Require(Value(inventory, "ids").ValueKind == JsonValueKind.String && Value(inventory, "ids").GetString() == "",
			"the cargo carrier must have an empty inventory before reconnecting: " + inventory);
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
		await CheckCargoOwnerAsync(context, "IP reconnect", cancellationToken).ConfigureAwait(false);
	}

	private static async Task CheckCargoOwnerAsync(CaseContext context, string transition, CancellationToken cancellationToken)
	{
		var guest = await WaitAsync(() => Probe(context, true, "read", cancellationToken),
			state => Flag(state, "cargo") && Flag(state, "cargoVisible"), cancellationToken).ConfigureAwait(false);
		var host = await Probe(context, false, "read", cancellationToken).ConfigureAwait(false);
		context.Read("host after " + transition, host);
		context.Read("guest after " + transition, guest);
		Require(Flag(host, "ok") && !Flag(host, "cargo") && !Flag(host, "cargoVisible")
			&& Flag(guest, "cargo") && Flag(guest, "cargoVisible"), transition + " did not restore cargo only to its owner");
	}

	private static void AssertStillAtPod(JsonElement? state, string label) =>
		Require(Flag(state, "ok") && Number(state, "depth") == 9 && !Flag(state, "started") && !Flag(state, "regenerating"), label + " advanced the layer: " + state);

	private static Task<JsonElement?> Probe(CaseContext context, bool member, string mode, CancellationToken token) =>
		member ? context.MemberRecipeAsync("cargo-pod", token, ("mode", mode)) : context.RecipeAsync("cargo-pod", token, ("mode", mode));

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

	private static async Task<JsonElement?> WaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, CancellationToken token)
	{
		var budget = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		JsonElement? row;
		do
		{
			row = await read().ConfigureAwait(false);
		} while (!ready(row) && budget.Elapsed < TimeSpan.FromSeconds(35) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));
		return row;
	}

	private static bool WithinPod(JsonElement member, JsonElement? pod)
	{
		var dx = Number(member, "x") - Number(pod, "podX");
		var dy = Number(member, "y") - Number(pod, "podY");
		var radius = Number(pod, "radius");
		return (dx * dx) + (dy * dy) < radius * radius;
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
