using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// A host holds the game's crouch bind under a repaired drill pod. A living member outside must block it;
/// on the same pod, both inside opposite edges must descend together. Dead and disconnected members are
/// covered by <c>PodTeamGateTests</c>.
/// </summary>
internal sealed class PodTeamWaitCase : AcceptanceCase
{
	private const double HostEdge = -1.2;
	private const double MemberEdge = 1.2;
	private const double MemberOutside = 8;
	private const string Refusal = "[PodTrigger] the descent waits for every living member at the drill pod:";

	public override string Name => "pod-team-wait";
	public override CaseLeftovers Leaves => CaseLeftovers.Position;
	public override bool LeavesTheRunChanged => true;
	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		Require(members.Length == 1, "expected exactly one member on the host, got " + members.Length);
		context.UseMember(members[0]);
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var anchor = await BodyAsync(context, false, "anchor", 0, 0, 0, cancellationToken).ConfigureAwait(false);
		var memberBody = await BodyAsync(context, true, "read", 0, 0, 0, cancellationToken).ConfigureAwait(false);
		context.Read("host:anchor", anchor);
		context.Read("member:body", memberBody);
		Require(Bool(anchor, "ok") && Bool(anchor, "alive") && Bool(anchor, "simulated")
			&& Bool(memberBody, "ok") && Bool(memberBody, "alive") && Bool(memberBody, "simulated"),
			"need a clear pod anchor and two living, unpinned bodies");
		var hostId = Int(anchor, "bodyInstance");
		var memberId = Int(memberBody, "bodyInstance");
		var priorAchievementsDisabled = Bool(anchor, "achievementsDisabled");
		var x = Number(anchor, "x");
		var y = Number(anchor, "y");
		var baseline = await ReadLayersAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("host:before", baseline[0]);
		context.Read("member:before", baseline[1]);
		var depth = Int(baseline[0], "biomeDepth");
		Require(depth >= 0 && baseline.All(row => AtDepth(row, depth)), "the pair does not start on one settled layer");

		(string, string)[] PodArgs(string mode) => [("mode", mode), ("x", Format(x)), ("y", Format(y)),
			("achievementsDisabled", priorAchievementsDisabled ? "1" : "0")];
		Task<JsonElement?> Pod(string mode, CancellationToken token) => context.RecipeAsync("drill-pod-fixture", token, PodArgs(mode));
		Task<JsonElement?> ReadPod(CancellationToken token) => Pod("read", token);
		Task<JsonElement?> StageCrouch(string action, CancellationToken token) =>
			context.RecipeAsync("stage-bind", token, ("bind", "down"), ("action", action));

		var keyMayBeHeld = false;
		var attemptsFinished = false;
		try
		{
			var spawned = await Pod("spawn", cancellationToken).ConfigureAwait(false);
			context.Read("host:spawned", spawned);
			Require(Bool(spawned, "ok") && Bool(spawned, "achievementsDisabled") && !Bool(spawned, "working"),
				"the native unworked pod or achievement fence is missing: " + spawned);
			var podId = Int(spawned, "podInstance");
			x = Number(spawned, "podX");
			y = Number(spawned, "podY");
			// Only the host spawns. Creating a second prefab on the member would replicate back as a duplicate.
			await WaitForAsync(token => context.MemberRecipeAsync("drill-pod-fixture", token, PodArgs("replica")),
				row => Bool(row, "ok") && Int(row, "nearbyPods") == 1, 8, "member:replicated-pod", context, cancellationToken).ConfigureAwait(false);
			await PlaceAsync(context, false, hostId, x - 2.75, y - 0.5, cancellationToken).ConfigureAwait(false);
			var repair = await Pod("repair", cancellationToken).ConfigureAwait(false);
			context.Read("host:repair", repair);
			Require(Bool(repair, "ok") && Bool(repair, "working"), "native OnUse did not repair the pod: " + repair);
			await WaitForAsync(ReadPod, row => IdlePod(row) && !Bool(row, "kit"), 5, "host:repaired-idle", context, cancellationToken).ConfigureAwait(false);

			var logPath = context.HostLogPath;
			await StageMemberAsync(MemberOutside, "outside").ConfigureAwait(false);
			var outsideMark = AcceptanceLog.Mark(logPath);
			await PressAndObserveHoldAsync("outside").ConfigureAwait(false);
			var refusal = await AcceptanceLog.WaitAsync(logPath, outsideMark, Refusal, TimeSpan.FromSeconds(35), cancellationToken).ConfigureAwait(false);
			if (refusal is null)
			{
				context.Read("host:unresolved-hold", await ReadPod(cancellationToken));
			}
			await ReleaseCrouchAsync().ConfigureAwait(false);
			Require(refusal?.Contains(context.MemberId, StringComparison.Ordinal) == true,
				"the native press did not produce a fresh refusal naming the outside member: " + refusal);
			context.Note(refusal!);
			var refused = await ReadLayersAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("host:after-refusal", refused[0]);
			context.Read("member:after-refusal", refused[1]);
			Require(refused.All(row => AtDepth(row, depth)), "the outside member did not keep both clients on the baseline layer");

			// Do not replace/repair the pod or reset its fields. Releasing the key and leaving range
			// stops Update from refilling the timer; the production refusal must have cleared the latch.
			await PlaceAsync(context, false, hostId, x - 2.75, y - 0.5, cancellationToken).ConfigureAwait(false);
			await WaitForAsync(ReadPod, IdlePod, 5, "host:same-pod-reset", context, cancellationToken).ConfigureAwait(false);
			await StageMemberAsync(MemberEdge, "inside").ConfigureAwait(false);
			var insideMark = AcceptanceLog.Mark(logPath);
			await PressAndObserveHoldAsync("inside").ConfigureAwait(false);
			var started = await WaitForAsync(token => context.RecipeAsync("layer-state", token),
				row => StartedDescent(row, depth) || AcceptanceLog.Find(logPath, insideMark, Refusal) is not null,
				35, "host:inside-outcome", context, cancellationToken).ConfigureAwait(false);
			await ReleaseCrouchAsync().ConfigureAwait(false);
			Require(AcceptanceLog.Find(logPath, insideMark, Refusal) is null && StartedDescent(started, depth),
				"the host did not accept the same pod with both riders at opposite edges");
			attemptsFinished = true;

			// The body is pinned outside the pod. A low ceiling can force crouching there even with the key released.
			bool IdlePod(JsonElement? row) => Bool(row, "ok") && Int(row, "podInstance") == podId && Int(row, "nearbyPods") == 1 && Bool(row, "working")
				&& !Bool(row, "latched") && !Bool(row, "doPod") && Number(row, "held") == 0;

			async Task StageMemberAsync(double offset, string label)
			{
				await PlaceAsync(context, true, memberId, x + offset, y - 0.5, cancellationToken).ConfigureAwait(false);
				await WaitForAsync(token => context.RecipeAsync("pod-members", token),
					row => Value(row, "members") is { ValueKind: JsonValueKind.Array } remote
						&& remote.EnumerateArray().Any(member => Value(member, "steamId").GetString() == context.MemberId
							&& Math.Abs(Number(member, "x") - (x + offset)) < 0.15
							&& Math.Abs(Number(member, "y") - (y - 0.5)) < 1.1),
					8, "host:member-copy-" + label, context, cancellationToken).ConfigureAwait(false);
			}

			async Task PressAndObserveHoldAsync(string label)
			{
				keyMayBeHeld = true;
				var staged = await StageCrouch("down", cancellationToken).ConfigureAwait(false);
				context.Read("host:crouch-" + label, staged);
				Require(Bool(staged, "ok") && Bool(staged, "answered") && Int(staged, "staged") > 0,
					"the native crouch binding could not be staged: " + staged);
				await PlaceAsync(context, false, hostId, x + HostEdge, y - 0.5, cancellationToken).ConfigureAwait(false);
				await WaitForAsync(ReadPod, row => Bool(row, "ok") && Int(row, "podInstance") == podId
					&& Bool(row, "crouching") && !Bool(row, "latched") && Number(row, "held") is > 0.3 and < 4,
					8, "host:native-hold-" + label, context, cancellationToken).ConfigureAwait(false);
			}

			async Task ReleaseCrouchAsync()
			{
				var released = await StageCrouch("up", cancellationToken).ConfigureAwait(false);
				Require(Bool(released, "ok") && !Bool(released, "held"), "the crouch binding was not released: " + released);
				keyMayBeHeld = false;
			}
		}
		finally
		{
			var keyClean = !keyMayBeHeld || await CleanupAsync(context, "host:crouch-up", token => StageCrouch("up", token)).ConfigureAwait(false);
			var hostClean = await CleanupAsync(context, "host:unpin", token => BodyAsync(context, false, "unpin", 0, 0, hostId, token)).ConfigureAwait(false);
			var memberClean = await CleanupAsync(context, "member:unpin", token => BodyAsync(context, true, "unpin", 0, 0, memberId, token)).ConfigureAwait(false);
			var podClean = await CleanupAsync(context, "host:pod-cleanup", token => Pod("cleanup", token)).ConfigureAwait(false);
			Require(!attemptsFinished || (keyClean && hostClean && memberClean && podClean), "the drill pod fixture cleanup failed");
		}

		await WaitForAsync(token => context.RecipeAsync("layer-state", token), row => AtDepth(row, depth + 2), 55, "host:descended", context, cancellationToken).ConfigureAwait(false);
		await WaitForAsync(token => context.MemberRecipeAsync("layer-state", token), row => AtDepth(row, depth + 2), 55, "member:descended", context, cancellationToken).ConfigureAwait(false);
		if (depth + 2 is 2 or 3)
		{
			await VerifyCactusSpawnAsync(context, depth + 2, cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task VerifyCactusSpawnAsync(CaseContext context, int depth, CancellationToken cancellationToken)
	{
		async Task<JsonElement?> ReadPair(CancellationToken token)
		{
			var pair = await Task.WhenAll(context.RecipeAsync("cactus-spawn", token), context.MemberRecipeAsync("cactus-spawn", token)).ConfigureAwait(false);
			return JsonSerializer.SerializeToElement(new { host = pair[0], member = pair[1] });
		}

		// The guest may still be applying a layout. Unity defers destroying surplus copies until the end of the frame.
		JsonElement? previous = null;
		bool Settled(JsonElement? pair)
		{
			var host = Value(pair, "host");
			var member = Value(pair, "member");
			Require(Bool(host, "ok") && Bool(member, "ok") && Int(host, "biomeDepth") == depth && Int(member, "biomeDepth") == depth,
				"could not read the two generated spawn points at depth " + depth + ": " + pair);
			var fingerprint = Value(host, "fingerprint").ToString();
			if (Int(host, "count") <= 0 || Int(host, "count") != Int(member, "count") || fingerprint.Length == 0
				|| fingerprint != Value(member, "fingerprint").ToString())
			{
				previous = null;
				return false;
			}

			if (previous is null || fingerprint != Value(Value(previous, "host"), "fingerprint").ToString())
			{
				previous = pair;
				return false;
			}

			return Int(host, "frame") > Int(Value(previous, "host"), "frame") && Int(member, "frame") > Int(Value(previous, "member"), "frame");
		}

		var settled = await WaitForAsync(ReadPair, Settled, 12, "cactus:matching-layouts", context, cancellationToken).ConfigureAwait(false);
		foreach (var side in new[] { "host", "member" })
		{
			var reading = Value(settled, side);
			// In 1.0.2 the downward ray starts 5 below PlaceBody and the cactus rises at most 2.1 + 0.3 above the hit.
			Require(Number(reading, "highestY") <= Number(reading, "spawnY") - 2.6 + 0.001,
				side + " has a cactus above the native generation limit: " + reading);
			Require(Int(reading, "overlaps") == 0, side + " has a cactus intersecting its native spawn box: " + reading);
		}
	}

	private static Task<JsonElement?[]> ReadLayersAsync(CaseContext context, CancellationToken token) => Task.WhenAll(
		context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token));

	private static bool AtDepth(JsonElement? row, int depth) => Bool(row, "worldExists") && !Bool(row, "generating")
		&& !Bool(row, "regenerating") && Int(row, "biomeDepth") == depth;

	private static bool StartedDescent(JsonElement? row, int depth) => Bool(row, "ok")
		&& (Bool(row, "generating") || Bool(row, "regenerating") || Int(row, "biomeDepth") == depth + 2);

	private static async Task PlaceAsync(CaseContext context, bool member, int id, double x, double y, CancellationToken token)
	{
		var placed = await BodyAsync(context, member, "place", x, y, id, token).ConfigureAwait(false);
		context.Read(member ? "fixture:member-place" : "fixture:host-place", placed);
		Require(Bool(placed, "ok") && !Bool(placed, "simulated") && Near(placed, x, y), "could not pin the body at its fixture position: " + placed);
	}

	private static bool Near(JsonElement? row, double x, double y) => Math.Abs(Number(row, "x") - x) < 0.15 && Math.Abs(Number(row, "y") - y) < 0.15;

	private static Task<JsonElement?> BodyAsync(CaseContext context, bool member, string mode, double x, double y, int id, CancellationToken token)
	{
		(string, string)[] args = [("mode", mode), ("x", Format(x)), ("y", Format(y)), ("bodyInstance", id.ToString(CultureInfo.InvariantCulture))];
		return member ? context.MemberRecipeAsync("drill-pod-body", token, args) : context.RecipeAsync("drill-pod-body", token, args);
	}

	private static async Task<JsonElement?> WaitForAsync(Func<CancellationToken, Task<JsonElement?>> read, Func<JsonElement?, bool> ready,
		int seconds, string label, CaseContext context, CancellationToken token)
	{
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
		deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		JsonElement? row = null;
		try
		{
			do
			{
				row = await read(deadline.Token).ConfigureAwait(false);
				if (ready(row))
				{
					return row;
				}
			}
			while (await tick.WaitForNextTickAsync(deadline.Token).ConfigureAwait(false));
		}
		catch (OperationCanceledException) when (!token.IsCancellationRequested)
		{
			throw new AssertionException(label + " not observed within " + seconds + " s: " + row);
		}
		finally
		{
			context.Read(label, row);
		}

		throw new AssertionException(label + " not observed: " + row);
	}

	private static async Task<bool> CleanupAsync(CaseContext context, string label, Func<CancellationToken, Task<JsonElement?>> cleanup)
	{
		using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
		try
		{
			var row = await cleanup(deadline.Token).ConfigureAwait(false);
			context.Read(label, row);
			return Bool(row, "ok");
		}
		catch (Exception error)
		{
			context.Note(label + " failed: " + error.Message);
			return false;
		}
	}

	private static JsonElement Value(JsonElement? row, string key) => row is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(key, out var value) ? value : default;
	private static bool Bool(JsonElement? row, string key) => Value(row, key).ValueKind == JsonValueKind.True;
	private static int Int(JsonElement? row, string key) => Value(row, key) is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : -1;
	private static double Number(JsonElement? row, string key) => Value(row, key) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : double.NaN;
	private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
