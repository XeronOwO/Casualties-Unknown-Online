using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Checks that movement and pose input stay with their owner while the other client renders the remote body.</summary>
internal sealed class BodyPoseOwnershipCase : AcceptanceCase
{
	public override string Name => "body-pose-ownership";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var hostBefore = await context.RecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
		var memberBefore = await context.MemberRecipeAsync("body-motion", cancellationToken).ConfigureAwait(false);
		Require(Boolean(hostBefore, "ok") && Boolean(memberBefore, "ok"),
			"both local bodies must be readable before the ownership checks: host=" + Raw(hostBefore) + "; member=" + Raw(memberBefore));
		var hostPosition = Position(hostBefore);
		var memberPosition = Position(memberBefore);

		try
		{
			// Keep the receiver's real CUO window open: the remote proxy must keep
			// reflecting its owner even while that viewer is looking at a panel.
			await Task.WhenAll(BodyMovement.PlaceAsync(context, false, cancellationToken),
				BodyMovement.PlaceAsync(context, true, cancellationToken)).ConfigureAwait(false);
			await CheckOwnerAsync(context, ownerIsMember: false, cancellationToken).ConfigureAwait(false);
			await CheckOwnerAsync(context, ownerIsMember: true, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(18));
			await ReleaseAllAsync(context, cleanup.Token).ConfigureAwait(false);
			await context.Session.CloseWindowAsync(context.Session.HostUrl, cleanup.Token).ConfigureAwait(false);
			await context.Session.CloseWindowAsync(context.Session.MemberUrl, cleanup.Token).ConfigureAwait(false);
			await PlaceAsync(context, member: false, hostPosition, cleanup.Token).ConfigureAwait(false);
			await PlaceAsync(context, member: true, memberPosition, cleanup.Token).ConfigureAwait(false);
		}
	}

	private static async Task CheckOwnerAsync(CaseContext context, bool ownerIsMember, CancellationToken cancellationToken)
	{
		var ownerUrl = ownerIsMember ? context.Session.MemberUrl : context.Session.HostUrl;
		var viewerUrl = ownerIsMember ? context.Session.HostUrl : context.Session.MemberUrl;
		var ownerLabel = ownerIsMember ? "member" : "host";
		var ownerStart = await ReadMotionAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
		var viewerStart = await ReadBodiesAsync(context, !ownerIsMember, cancellationToken).ConfigureAwait(false);
		var viewerLocalStart = Body(viewerStart, local: true);
		Require(Body(viewerStart, local: false) is not null && viewerLocalStart is not null,
			$"the {ownerLabel}'s receiver did not expose exactly the local body and a remote clone: {Raw(viewerStart)}");

		await context.Session.ActionAsync(viewerUrl, "open-window", cancellationToken).ConfigureAwait(false);
		await context.Session.WaitUntilAsync(viewerUrl, state => Boolean(state, "windowVisible"),
			TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);

		var walkOrigin = Position(ownerStart);
		var preferredDirection = walkOrigin.X < 4 ? "right" : "left";
		var directions = new[] { preferredDirection, preferredDirection == "right" ? "left" : "right" };
		// Release at the observed displacement. Holding until the interpolated remote
		// catches a moving owner can carry the body over the edge of the platform.
		(JsonElement? Owner, JsonElement? Viewer) walk = (null, null);
		foreach (var direction in directions)
		{
			var directionSign = direction == "right" ? 1 : -1;
			if (direction != preferredDirection)
			{
				await BodyMovement.PlaceAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
			}
			try
			{
				var input = await HoldAndObserveAsync(context, ownerIsMember, direction, cancellationToken,
					"body-motion",
					pair => Number(pair.Owner, "moveX") is { } move && Math.Abs(move - directionSign) < 0.5
						&& Number(pair.Owner, "posX") is { } x && (x - walkOrigin.X) * directionSign > 3.0
						&& Body(pair.Viewer, local: true) is { } viewer
						&& Near(Position(viewer), Position(viewerLocalStart), 0.5),
					$"walk {direction} clear of the starting pod", TimeSpan.FromSeconds(1.5)).ConfigureAwait(false);
				context.Read($"{ownerLabel} walk input", input.Owner);
				walk = await WaitForPairAsync(context, ownerIsMember, "body-motion", cancellationToken,
					pair => (Position(pair.Owner).X - walkOrigin.X) * directionSign > 3.0
						&& Body(pair.Viewer, local: false) is { } clone
						&& Near(Position(clone), Position(pair.Owner), 1.5)
						&& Body(pair.Viewer, local: true) is { } viewer
						&& Near(Position(viewer), Position(viewerLocalStart), 0.5),
					$"clone after walking {direction} with receiver panel open").ConfigureAwait(false);
				break;
			}
			catch (AssertionException exception) when (direction == preferredDirection)
			{
				context.Note($"{ownerLabel} walk {direction} did not clear the pod, returning to the start: {exception.Message}");
			}
		}
		context.Read($"{ownerLabel} walk owner, receiver panel open", walk.Owner);
		context.Read($"{ownerLabel} walk viewer, receiver panel open", walk.Viewer);

		var crouch = await HoldAndObserveAsync(context, ownerIsMember, "down", cancellationToken,
			"body-ownership", pair =>
			{
				var ownerBody = Body(pair.Owner, local: true);
				var clone = Body(pair.Viewer, local: false);
				var viewerLocal = Body(pair.Viewer, local: true);
				return ownerBody is not null && clone is not null && viewerLocal is not null
					&& Boolean(ownerBody, "crouching") && Boolean(clone, "crouching")
					&& Number(ownerBody, "bodyAnim") is > 100
					&& Number(ownerBody, "armAnim") is > 100
					&& Number(clone, "bodyAnim") is > 100
					&& Number(clone, "armAnim") is > 100
					&& !Boolean(viewerLocal, "crouching");
			}, "crouch").ConfigureAwait(false);
		var crouchOwnerBody = Body(crouch.Owner, local: true);
		var crouchClone = Body(crouch.Viewer, local: false);
		var crouchViewerLocal = Body(crouch.Viewer, local: true);
		Require(crouchOwnerBody is not null && crouchClone is not null && crouchViewerLocal is not null
			&& Boolean(crouchOwnerBody, "crouching") && Boolean(crouchClone, "crouching")
			&& Number(crouchOwnerBody, "bodyAnim") is > 100
			&& Number(crouchOwnerBody, "armAnim") is > 100
			&& Number(crouchClone, "bodyAnim") is > 100
			&& Number(crouchClone, "armAnim") is > 100
			&& !Boolean(crouchViewerLocal, "crouching"),
			$"the {ownerLabel}'s crouch was not confined to the owner and remote clone: owner={Raw(crouch.Owner)}; viewer={Raw(crouch.Viewer)}");
		context.Read($"{ownerLabel} crouch owner, receiver panel open", crouch.Owner);
		context.Read($"{ownerLabel} crouch viewer, receiver panel open", crouch.Viewer);

		await ReleaseAsync(context, ownerIsMember, "down", cancellationToken).ConfigureAwait(false);
		var settledIdleSamples = 0;
		var idle = await WaitForPairAsync(context, ownerIsMember, "body-ownership", cancellationToken, pair =>
		{
			var owner = Body(pair.Owner, local: true);
			var clone = Body(pair.Viewer, local: false);
			var local = Body(pair.Viewer, local: true);
			var settled = owner is not null && clone is not null && local is not null
				&& !Boolean(owner, "crouching") && !Boolean(clone, "crouching")
				&& !Boolean(local, "crouching")
				&& Number(owner, "crouch") is < 0.05
				&& Number(clone, "crouch") is < 0.05
				&& Number(local, "crouch") is < 0.05
				&& Number(owner, "bodyAnim") is < 500
				&& Number(owner, "armAnim") is < 500
				&& Number(clone, "bodyAnim") is < 500
				&& Number(clone, "armAnim") is < 500
				&& Near(Position(clone), Position(owner), 1.5)
				&& Near(Position(local), Position(viewerLocalStart), 0.5);
			settledIdleSamples = settled ? settledIdleSamples + 1 : 0;
			return settledIdleSamples >= 2;
		}, "idle after crouch release").ConfigureAwait(false);
		context.Read($"{ownerLabel} idle owner after crouch release", idle.Owner);
		context.Read($"{ownerLabel} idle viewer after crouch release", idle.Viewer);
		await BodyDetail.CaptureAsync(context, $"{ownerLabel}-idle", ownerIsMember, cancellationToken).ConfigureAwait(false);

		await BodyMovement.PlaceAsync(context, ownerIsMember, cancellationToken, jump: true).ConfigureAwait(false);
		var jumpReady = await WaitForOwnerStateAsync(context, ownerIsMember, cancellationToken, state =>
			Boolean(state, "grounded") && Boolean(state, "standing") && Boolean(state, "movingAllowed")
			&& !Boolean(state, "forceWalk") && Number(state, "jumpCooldown") is <= 0,
			"the owner never became ready for a native jump").ConfigureAwait(false);
		context.Read($"{ownerLabel} grounded on the shared floor", jumpReady);
		var viewerJumpOrigin = Position(viewerLocalStart);
		(JsonElement? Owner, JsonElement? Viewer) jump = (null, null);
		var jumped = false;
		var jumpDeadline = DeadlineAfter(TimeSpan.FromSeconds(6));
		for (var attempt = 0; attempt < 3 && !jumped && Stopwatch.GetTimestamp() < jumpDeadline; attempt++)
		{
			await WaitForOwnerStateUntilAsync(context, ownerIsMember, cancellationToken, state =>
				Boolean(state, "grounded") && Boolean(state, "standing") && Boolean(state, "movingAllowed")
				&& !Boolean(state, "forceWalk") && Number(state, "jumpCooldown") is <= 0,
				jumpDeadline, "the owner was not grounded for the native jump retry").ConfigureAwait(false);
			var inputBefore = await ReadNativeInputStateAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
			var keyDown = await StageBindAsync(context, ownerIsMember, "jump", "down", cancellationToken).ConfigureAwait(false);
			context.Read($"{ownerLabel} jump input attempt {attempt + 1}", keyDown);
			Require(Boolean(keyDown, "ok") && Boolean(keyDown, "answered"), "the owner's native jump binding was not staged: " + Raw(keyDown));
			var afterStage = await ReadNativeInputStateAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
			context.Read($"{ownerLabel} post-stage input read {attempt + 1}", afterStage);
			var sampledPairs = 0;
			var airborneSamples = 0;
			double? peakOwnerY = null;
			double? peakOwnerVelocity = null;
			double? peakCloneY = null;
			double? peakOwnerCloneGap = null;
			int? peakOwnerFrame = null;
			try
			{
				var attemptDeadline = Math.Min(jumpDeadline, DeadlineAfter(TimeSpan.FromSeconds(2)));
				jump = await WaitForPairUntilAsync(context, ownerIsMember, "layer-panel-state", cancellationToken, attemptDeadline, pair =>
			{
				var ownerY = Number(pair.Owner, "bodyY");
				var velocityY = Number(pair.Owner, "jumpVelocity");
				sampledPairs++;
				if (ownerY is { } sampledOwnerY && (peakOwnerY is null || sampledOwnerY > peakOwnerY.Value))
				{
					peakOwnerY = sampledOwnerY;
					peakOwnerFrame = Number(pair.Owner, "frame") is { } sampledFrame ? (int)sampledFrame : null;
				}
				if (velocityY is { } sampledVelocity && (peakOwnerVelocity is null || sampledVelocity > peakOwnerVelocity.Value))
				{
					peakOwnerVelocity = sampledVelocity;
				}
				if (velocityY is > 0.5 && !Boolean(pair.Owner, "grounded"))
				{
					airborneSamples++;
				}
				var clone = Body(pair.Viewer, local: false);
				var viewerLocal = Body(pair.Viewer, local: true);
				var cloneY = clone is null ? null : Number(clone, "y");
				if (cloneY is { } sampledCloneY && (peakCloneY is null || sampledCloneY > peakCloneY.Value))
				{
					peakCloneY = sampledCloneY;
				}
				if (ownerY is { } currentOwnerY && cloneY is { } currentCloneY)
				{
					var gap = Math.Abs(currentCloneY - currentOwnerY);
					if (peakOwnerCloneGap is null || gap > peakOwnerCloneGap.Value)
					{
						peakOwnerCloneGap = gap;
					}
				}
				return ownerY is not null && velocityY is > 0.5
					&& !Boolean(pair.Owner, "grounded")
				&& clone is not null && cloneY is { } remoteY && viewerLocal is not null
					&& Math.Abs(remoteY - ownerY.Value) <= 1.5
				&& Near(Position(viewerLocal), viewerJumpOrigin, 0.5);
			}, "jump").ConfigureAwait(false);
				jumped = true;
				await BodyDetail.CaptureAsync(context, $"{ownerLabel}-jump", ownerIsMember, cancellationToken).ConfigureAwait(false);
			}
			catch (AssertionException exception)
			{
				var inputAfter = await ReadNativeInputStateAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
				var ownerAfter = await ReadLayerStateAsync(context, ownerIsMember, cancellationToken).ConfigureAwait(false);
				context.Read($"{ownerLabel} jump attempt {attempt + 1} input trail", inputAfter);
				context.Read($"{ownerLabel} jump attempt {attempt + 1} owner state", ownerAfter);
				context.Note($"{ownerLabel} jump attempt {attempt + 1} sampled {sampledPairs} pairs, {airborneSamples} airborne; peak owner y={peakOwnerY?.ToString("F3", CultureInfo.InvariantCulture) ?? "?"} at frame {peakOwnerFrame?.ToString(CultureInfo.InvariantCulture) ?? "?"}, peak velocity={peakOwnerVelocity?.ToString("F3", CultureInfo.InvariantCulture) ?? "?"}, peak clone y={peakCloneY?.ToString("F3", CultureInfo.InvariantCulture) ?? "?"}, largest owner/clone gap={peakOwnerCloneGap?.ToString("F3", CultureInfo.InvariantCulture) ?? "?"}.");
				var beforeAnswers = Number(inputBefore, "keyDownAnswers");
				var afterAnswers = Number(inputAfter, "keyDownAnswers");
				context.Note($"{ownerLabel} jump attempt {attempt + 1} failed; staged-key down answers changed {beforeAnswers?.ToString(CultureInfo.InvariantCulture) ?? "?"}->{afterAnswers?.ToString(CultureInfo.InvariantCulture) ?? "?"}; {exception.Message}");
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await ReleaseAsync(context, ownerIsMember, "jump", cleanup.Token).ConfigureAwait(false);
			}
		}

		Require(jumped,
			$"the {ownerLabel}'s jump did not reach its owner/remote view after three staged edges: owner={Raw(jump.Owner)}; viewer={Raw(jump.Viewer)}");
		context.Read($"{ownerLabel} jump owner, receiver panel open", jump.Owner);
		context.Read($"{ownerLabel} jump viewer, receiver panel open", jump.Viewer);
		await context.Session.CloseWindowAsync(viewerUrl, cancellationToken).ConfigureAwait(false);
	}

	private static async Task<(JsonElement? Owner, JsonElement? Viewer)> HoldAndObserveAsync(
		CaseContext context,
		bool ownerIsMember,
		string bind,
		CancellationToken cancellationToken,
		string ownerRecipe,
		Func<(JsonElement? Owner, JsonElement? Viewer), bool> ready,
		string phase,
		TimeSpan? timeout = null)
	{
		var down = await StageBindAsync(context, ownerIsMember, bind, "down", cancellationToken).ConfigureAwait(false);
		Require(Boolean(down, "ok") && Boolean(down, "answered"),
			$"the {bind} binding could not be staged for {phase}: {Raw(down)}");
		try
		{
			var pair = await WaitForPairAsync(context, ownerIsMember, ownerRecipe, cancellationToken, ready, phase, timeout).ConfigureAwait(false);
			var owner = ownerIsMember ? "member" : "host";
			var action = bind == "down" ? "crouch" : "walk";
			await BodyDetail.CaptureAsync(context, $"{owner}-{action}", ownerIsMember, cancellationToken).ConfigureAwait(false);
			return pair;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			await ReleaseAsync(context, ownerIsMember, bind, cleanup.Token).ConfigureAwait(false);
		}
	}

	private static async Task<(JsonElement? Owner, JsonElement? Viewer)> WaitForPairAsync(
		CaseContext context,
		bool ownerIsMember,
		string ownerRecipe,
		CancellationToken cancellationToken,
		Func<(JsonElement? Owner, JsonElement? Viewer), bool> predicate,
		string phase,
		TimeSpan? timeout = null)
	{
		var deadline = DeadlineAfter(timeout ?? TimeSpan.FromSeconds(4));
		return await WaitForPairUntilAsync(context, ownerIsMember, ownerRecipe, cancellationToken,
			deadline, predicate, phase).ConfigureAwait(false);
	}

	private static async Task<(JsonElement? Owner, JsonElement? Viewer)> WaitForPairUntilAsync(
		CaseContext context,
		bool ownerIsMember,
		string ownerRecipe,
		CancellationToken cancellationToken,
		long deadline,
		Func<(JsonElement? Owner, JsonElement? Viewer), bool> predicate,
		string phase)
	{
		(JsonElement? Owner, JsonElement? Viewer) last = (null, null);
		while (Stopwatch.GetTimestamp() < deadline)
		{
			last = await ReadPairAsync(context, ownerIsMember, ownerRecipe, cancellationToken).ConfigureAwait(false);
			if (predicate(last))
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException($"{phase} did not reach its owner/remote view on time: owner={Raw(last.Owner)}; viewer={Raw(last.Viewer)}");
	}

	private static async Task<JsonElement?> WaitForOwnerStateAsync(
		CaseContext context,
		bool ownerIsMember,
		CancellationToken cancellationToken,
		Func<JsonElement?, bool> predicate,
		string failure)
	{
		return await WaitForOwnerStateUntilAsync(context, ownerIsMember, cancellationToken, predicate,
			DeadlineAfter(TimeSpan.FromSeconds(8)), failure).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> WaitForOwnerStateUntilAsync(
		CaseContext context,
		bool ownerIsMember,
		CancellationToken cancellationToken,
		Func<JsonElement?, bool> predicate,
		long deadline,
		string failure)
	{
		JsonElement? last = null;
		while (Stopwatch.GetTimestamp() < deadline)
		{
			var state = ownerIsMember
				? await context.MemberRecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false)
				: await context.RecipeAsync("layer-panel-state", cancellationToken).ConfigureAwait(false);
			last = state;
			if (predicate(state))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException(failure + ": " + Raw(last));
	}

	private static long DeadlineAfter(TimeSpan timeout) =>
		Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);

	private static async Task<(JsonElement? Owner, JsonElement? Viewer)> ReadPairAsync(
		CaseContext context, bool ownerIsMember, string ownerRecipe, CancellationToken cancellationToken)
	{
		var ownerTask = ownerIsMember
			? context.MemberRecipeAsync(ownerRecipe, cancellationToken)
			: context.RecipeAsync(ownerRecipe, cancellationToken);
		var viewerTask = ownerIsMember
			? context.RecipeAsync("body-ownership", cancellationToken)
			: context.MemberRecipeAsync("body-ownership", cancellationToken);
		await Task.WhenAll(ownerTask, viewerTask).ConfigureAwait(false);
		return (await ownerTask.ConfigureAwait(false), await viewerTask.ConfigureAwait(false));
	}

	private static Task<JsonElement?> ReadMotionAsync(CaseContext context, bool member, CancellationToken cancellationToken) =>
		member ? context.MemberRecipeAsync("body-motion", cancellationToken) : context.RecipeAsync("body-motion", cancellationToken);

	private static Task<JsonElement?> ReadNativeInputStateAsync(CaseContext context, bool member, CancellationToken cancellationToken) =>
		member ? context.MemberRecipeAsync("native-input-state", cancellationToken) : context.RecipeAsync("native-input-state", cancellationToken);

	private static Task<JsonElement?> ReadLayerStateAsync(CaseContext context, bool member, CancellationToken cancellationToken) =>
		member ? context.MemberRecipeAsync("layer-panel-state", cancellationToken) : context.RecipeAsync("layer-panel-state", cancellationToken);

	private static Task<JsonElement?> ReadBodiesAsync(CaseContext context, bool member, CancellationToken cancellationToken) =>
		member ? context.MemberRecipeAsync("body-ownership", cancellationToken) : context.RecipeAsync("body-ownership", cancellationToken);

	private static Task<JsonElement?> StageBindAsync(CaseContext context, bool member, string bind, string action, CancellationToken cancellationToken) =>
		member
			? context.MemberRecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", action))
			: context.RecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", action));

	private static async Task ReleaseAsync(CaseContext context, bool member, string bind, CancellationToken cancellationToken)
	{
		var result = await StageBindAsync(context, member, bind, "up", cancellationToken).ConfigureAwait(false);
		Require(Boolean(result, "ok"), $"the {bind} binding failed to release: {Raw(result)}");
	}

	private static async Task ReleaseAllAsync(CaseContext context, CancellationToken cancellationToken)
	{
		foreach (var member in new[] { false, true })
		{
			foreach (var bind in new[] { "right", "down", "jump" })
			{
				try
				{
					await ReleaseAsync(context, member, bind, cancellationToken).ConfigureAwait(false);
				}
				catch (Exception exception) when (exception is DriverException or AssertionException or OperationCanceledException)
				{
					context.Note($"could not release {bind} on {(member ? "member" : "host")}: {exception.Message}");
				}
			}
		}
	}

	private static async Task PlaceAsync(CaseContext context, bool member, (double X, double Y) position, CancellationToken cancellationToken)
	{
		var result = member
			? await context.MemberRecipeAsync("body-place", cancellationToken,
				("x", position.X.ToString(CultureInfo.InvariantCulture)), ("y", position.Y.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false)
			: await context.RecipeAsync("body-place", cancellationToken,
				("x", position.X.ToString(CultureInfo.InvariantCulture)), ("y", position.Y.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
		Require(Boolean(result, "ok"), $"could not restore {(member ? "member" : "host")} position: {Raw(result)}");
	}

	private static (double X, double Y) Position(JsonElement? state) =>
		(Number(state, "posX") ?? Number(state, "bodyX") ?? Number(state, "x") ?? throw new AssertionException("missing body X: " + Raw(state)),
		 Number(state, "posY") ?? Number(state, "bodyY") ?? Number(state, "y") ?? throw new AssertionException("missing body Y: " + Raw(state)));

	private static bool Near((double X, double Y) left, (double X, double Y) right, double tolerance) =>
		Math.Abs(left.X - right.X) <= tolerance && Math.Abs(left.Y - right.Y) <= tolerance;

	private static JsonElement? Body(JsonElement? state, bool local)
	{
		if (state is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("bodies", out var bodies)
			|| bodies.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		foreach (var body in bodies.EnumerateArray())
		{
			if (Boolean(body, "local") == local)
			{
				return body;
			}
		}

		return null;
	}

	private static bool Boolean(JsonElement? state, string property) =>
		state is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static double? Number(JsonElement? state, string property)
	{
		if (state is not { ValueKind: JsonValueKind.Object } element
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

	private static string Raw(JsonElement? state) => state?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
