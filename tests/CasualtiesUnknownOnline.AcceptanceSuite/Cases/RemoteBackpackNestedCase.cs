using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Both viewers navigate the native container panels, not the clone's item tree.</summary>
internal sealed class RemoteBackpackNestedCase : AcceptanceCase
{
	public override string Name => "remote-backpack-nested";

	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = context.Session.HostUrl;
		var member = context.Session.MemberUrl;
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		var hostId = Text(await context.Session.ActionAsync(host, "state", cancellationToken).ConfigureAwait(false), "steamId");
		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		Require(members.Length == 1 && hostId is not ("" or "0"), "nested view needs one host and one member");
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));

		var original = Text(await RecipeAsync(host, "host-rules-read", cancellationToken).ConfigureAwait(false), "remoteBackpackAccess");
		Require(original is "allow" or "unconscious_or_dead" or "deny", "the host did not report a backpack rule to restore");
		try
		{
			await SetRuleAsync("allow", cancellationToken).ConfigureAwait(false);
			await ViewAsync(host, member, members[0], checkPolicy: false).ConfigureAwait(false);
			await ViewAsync(member, host, hostId, checkPolicy: true).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await SetRuleAsync(original, cleanup.Token).ConfigureAwait(false);
		}

		async Task ViewAsync(string viewer, string owner, string ownerId, bool checkPolicy)
		{
			var role = viewer == host ? "host" : "member";
			var id = ulong.Parse(ownerId, CultureInfo.InvariantCulture);
			var control = $"member.open_backpack.{id:X}";
			await RecipeAsync(owner, "clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
			var items = new Items(await ProvideAsync("duffelbag").ConfigureAwait(false), await ProvideAsync("trashbag").ConfigureAwait(false), await ProvideAsync("bandage").ConfigureAwait(false));
			var before = await ProbeAsync(owner, "seed", items, cancellationToken).ConfigureAwait(false);
			Require(HasNativeFixture(before), "the owner's native LoadItem did not produce a carried bag with an empty nested bag and a sibling: " + Raw(before));
			context.Read(role + " owner before viewing", before);
			var outerSlots = new[] { $"{items.Inner}:trashbag:{ownerId}", $"{items.Sibling}:bandage:{ownerId}" };
			var camera = await ProbeAsync(viewer, "zoom", items, cancellationToken, zoom: "8").ConfigureAwait(false);
			var zoom = Raw(Property(camera, "zoom"));
			Require(Property(camera, "zoom") is { ValueKind: JsonValueKind.Number } cameraZoom && cameraZoom.TryGetSingle(out var value) && value > 0, "could not stage a visible camera: " + Raw(camera));
			Exception? failure = null;
			try
			{
				await AimAsync(viewer, await ScreenCenterAsync(viewer, items, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
				await OpenViewAsync(readOnly: false).ConfigureAwait(false);
				await ReadSelectionAsync(items.Outer, outerSlots, "outer", readOnly: false).ConfigureAwait(false);
				await ReadSelectionAsync(items.Inner, [], "inner", readOnly: false).ConfigureAwait(false);
				await ReadSelectionAsync(items.Outer, outerSlots, "returned outer", readOnly: false).ConfigureAwait(false);
				await CloseViewAsync(viewer, items, cancellationToken).ConfigureAwait(false);
				await ProbeAsync(viewer, "zoom", items, cancellationToken, zoom: zoom).ConfigureAwait(false);
				Require(True(await ProbeAsync(viewer, "edge-camera", items, cancellationToken).ConfigureAwait(false), "ok"), "could not stage the top-edge control");
				await AimAsync(viewer, await ScreenCenterAsync(viewer, items, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
				await OpenViewAsync(readOnly: false).ConfigureAwait(false);
				await AwaitAsync(() => ProbeAsync(viewer, "viewport", items, cancellationToken),
					reading => Property(reading, "edge") is { ValueKind: JsonValueKind.Number } edge && edge.GetSingle() is >= 0.77f and <= 0.91f,
					"the focused teammate did not settle near the top edge", cancellationToken).ConfigureAwait(false);
				await ReadSelectionAsync(items.Outer, outerSlots, "edge outer", readOnly: false).ConfigureAwait(false);
				var fitted = await AwaitAsync(() => ProbeAsync(viewer, "viewport", items, cancellationToken), TopEdgeReachable,
					"the container or the radial slots left the viewport, or the ring moved farther than necessary", cancellationToken).ConfigureAwait(false);
				context.Read(role + " top-edge viewport", fitted);
				await ReadSelectionAsync(items.Inner, [], "edge inner", readOnly: false).ConfigureAwait(false);
				await CloseViewAsync(viewer, items, cancellationToken).ConfigureAwait(false);
				await ProbeAsync(viewer, "restore-camera", items, cancellationToken).ConfigureAwait(false);
				await ProbeAsync(viewer, "zoom", items, cancellationToken, zoom: "8").ConfigureAwait(false);
				if (checkPolicy)
				{
					await SetRuleAsync("unconscious_or_dead", cancellationToken).ConfigureAwait(false);
					await OpenViewAsync(readOnly: true).ConfigureAwait(false);
					await ReadSelectionAsync(items.Outer, outerSlots, "view-only outer", readOnly: true).ConfigureAwait(false);
					await ReadSelectionAsync(items.Inner, [], "view-only inner", readOnly: true).ConfigureAwait(false);
					await SetRuleAsync("deny", cancellationToken).ConfigureAwait(false);
					var denied = await AwaitAsync(() => ProbeAsync(viewer, "read", items, cancellationToken), Closed,
						"the new rule did not close the native panel and clear its slots", cancellationToken).ConfigureAwait(false);
					context.Read("member panel after deny", denied);
					var page = await ShowPlayersAsync(viewer, cancellationToken).ConfigureAwait(false);
					Require(!HasControl(page, control), "the member can still open the denied pack: " + Raw(page));
					await context.Session.ActionAsync(viewer, "close-window", cancellationToken).ConfigureAwait(false);
				}

				var after = await ProbeAsync(owner, "owner", items, cancellationToken).ConfigureAwait(false);
				context.Read(role + " owner after viewing", after);
				Require(HasNativeFixture(after), "the viewer changed the owner's native items: " + Raw(after));
			}
			catch (Exception exception)
			{
				failure = exception;
				throw;
			}
			finally
			{
				await CleanUpAsync(async token =>
				{
					await context.Session.ActionAsync(viewer, "close-window", token).ConfigureAwait(false);
					var viewing = await ProbeAsync(viewer, "read", items, token).ConfigureAwait(false);
					if (True(viewing, "radial") && Text(viewing, "focused") == ownerId)
					{
						await CloseViewAsync(viewer, items, token).ConfigureAwait(false);
					}
				}, "close the view", 30).ConfigureAwait(false);
				await CleanUpAsync(async token =>
				{
					await RecipeAsync(viewer, "virtual-input", token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")).ConfigureAwait(false);
					await ProbeAsync(viewer, "restore-camera", items, token).ConfigureAwait(false);
					await ProbeAsync(viewer, "zoom", items, token, zoom: zoom).ConfigureAwait(false);
				}, "restore input and camera", 10).ConfigureAwait(false);
			}

			async Task CleanUpAsync(Func<CancellationToken, Task> step, string label, int seconds)
			{
				using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
				try
				{
					await step(deadline.Token).ConfigureAwait(false);
				}
				catch (Exception exception)
				{
					context.Note($"{role} cleanup could not {label}: {exception.Message}");
					failure ??= new AssertionException($"{role} cleanup could not {label}: {exception.Message}");
				}
			}

			if (failure is not null)
			{
				throw failure;
			}

			async Task<string> ProvideAsync(string type)
			{
				var reading = await RecipeAsync(owner, "item-provide", cancellationToken, ("type", type), ("mode", "create")).ConfigureAwait(false);
				var instance = Text(reading, "instanceId");
				Require(True(reading, "onBody") && instance is not ("" or "0"), $"could not give {type} to the owner: {Raw(reading)}");
				return instance;
			}

			async Task OpenViewAsync(bool readOnly)
			{
				await AwaitAsync(() => RecipeAsync(viewer, "close-wound-view", cancellationToken),
					state => True(state, "ok") && IsBoolean(state, "woundView", false) && IsBoolean(state, "crafting", false) && IsBoolean(state, "trade", false),
					"native panels did not close before opening the backpack", cancellationToken).ConfigureAwait(false);
				await ShowPlayersAsync(viewer, cancellationToken).ConfigureAwait(false);
				await AwaitAsync(async () => await context.Session.ActionAsync(viewer, "state", cancellationToken).ConfigureAwait(false),
					state => HasControl(state, control), "the backpack control was not offered", cancellationToken).ConfigureAwait(false);
				await ClickAsync(viewer, control, cancellationToken).ConfigureAwait(false);
				var focus = await AwaitAsync(() => ProbeAsync(viewer, "read", items, cancellationToken),
					state => Text(state, "focused") == ownerId && True(state, "radial") && IsBoolean(state, "readOnly", readOnly),
					"the actual backpack control did not open the expected focus", cancellationToken).ConfigureAwait(false);
				context.Read(role + (readOnly ? " view-only focus" : " focus"), focus);
			}

			async Task ReadSelectionAsync(string wanted, string[] expectedSlots, string step, bool readOnly)
			{
				int? aimedFrame = null;
				var hit = await AwaitAsync(async () =>
				{
					var atPointer = await ProbeAsync(viewer, "hit", items, cancellationToken, wanted).ConfigureAwait(false);
					// Moving the pointer pans the native camera. The remote ring and its child slots follow that pan.
					if (CenteredHit(atPointer, wanted))
					{
						return atPointer;
					}

					aimedFrame = null;
					if (True(atPointer, "ok"))
					{
						await AimAsync(viewer, atPointer, cancellationToken).ConfigureAwait(false);
					}
					return atPointer;
				}, reading =>
				{
					if (!CenteredHit(reading, wanted)
						|| !int.TryParse(Text(reading, "frame"), CultureInfo.InvariantCulture, out var frame))
					{
						return false;
					}

					aimedFrame ??= frame;
					return frame > aimedFrame;
				}, $"no stable native pointer hit for {step} ({wanted})", cancellationToken).ConfigureAwait(false);
				context.Read(role + " aimed at " + step, hit);
				await StageBindAsync(viewer, "iteminteract", "down", cancellationToken).ConfigureAwait(false);
				try
				{
					var picked = await AwaitAsync(() => ProbeAsync(viewer, "read", items, cancellationToken), state => Text(state, "drag") is not ("" or "0"),
						$"the native press did not pick up {step} ({wanted}); settled hit: {Raw(hit)}", cancellationToken).ConfigureAwait(false);
					Require(Text(picked, "drag") == wanted, $"the native press picked up the wrong item for {step} ({wanted}); settled hit: {Raw(hit)}; pick: {Raw(picked)}");
				}
				finally
				{
					using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
					await StageBindAsync(viewer, "iteminteract", "up", release.Token).ConfigureAwait(false);
				}

				var reading = await AwaitAsync(() => ProbeAsync(viewer, "read", items, cancellationToken), state =>
					True(state, "panel") && Text(state, "container") == wanted && Text(state, "owner") == ownerId
					&& Text(state, "focused") == ownerId && IsBoolean(state, "readOnly", readOnly) && Text(state, "drag") == "0"
					&& Property(state, "zoom") is { ValueKind: JsonValueKind.Number } scale && scale.GetSingle() >= 0.98f
					&& HasSlots(state, expectedSlots),
					$"the native panel did not draw {step}", cancellationToken).ConfigureAwait(false);
				context.Read(role + " " + step, reading);
			}
		}

		async Task SetRuleAsync(string value, CancellationToken token)
		{
			var written = await RecipeAsync(host, "console-run", token, ("line", "/gamerule remote_backpack_access " + value)).ConfigureAwait(false);
			Require(True(written, "accepted"), "the host rule command failed: " + Raw(written));
			await AwaitAsync(() => RecipeAsync(member, "host-rules-read", token),
				state => True(state, "announced") && Text(state, "remoteBackpackAccess") == value,
				"the member did not receive remote_backpack_access=" + value, token).ConfigureAwait(false);
		}

		async Task<JsonElement> ShowPlayersAsync(string url, CancellationToken token)
		{
			await context.Session.ActionAsync(url, "open-window", token).ConfigureAwait(false);
			await AwaitAsync(async () => await context.Session.ActionAsync(url, "state", token).ConfigureAwait(false),
				state => HasControl(state, "tab.players"), "the Online UI players tab was not visible", token).ConfigureAwait(false);
			await ClickAsync(url, "tab.players", token).ConfigureAwait(false);
			return (await AwaitAsync(async () => await context.Session.ActionAsync(url, "state", token).ConfigureAwait(false),
				state => Text(state, "page") == "Players", "the Players tab did not open", token).ConfigureAwait(false))!.Value;
		}

		async Task CloseViewAsync(string url, Items items, CancellationToken token)
		{
			var role = url == host ? "host" : "member";
			context.Read(role + " before inventory close", await ProbeAsync(url, "read", items, token).ConfigureAwait(false));
			var consoleBefore = await InputStateAsync(url, token).ConfigureAwait(false);
			context.Read(role + " console before inventory close", consoleBefore);
			if (True(consoleBefore, "console"))
			{
				var consoleDown = await RecipeAsync(url, "stage-bind", token, ("bind", "console"), ("action", "down")).ConfigureAwait(false);
				context.Read(role + " staged console close", consoleDown);
				Require(True(consoleDown, "ok") && True(consoleDown, "answered"), "could not stage the native console bind");
				try
				{
					var consoleClosed = await AwaitAsync(() => InputStateAsync(url, token),
						reading => IsBoolean(reading, "console", false), "the native console bind did not close the console", token).ConfigureAwait(false);
					context.Read(role + " console closed by native bind", consoleClosed);
				}
				finally
				{
					using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
					await StageBindAsync(url, "console", "up", release.Token).ConfigureAwait(false);
				}
			}

			var inputBefore = await InputStateAsync(url, token).ConfigureAwait(false);
			context.Read(role + " input before inventory close", inputBefore);
			var keyDownAnswersBefore = Property(inputBefore, "keyDownAnswers").GetInt32();
			try
			{
				var staged = await RecipeAsync(url, "stage-bind", token, ("bind", "toggleinventory"), ("action", "down")).ConfigureAwait(false);
				context.Read(role + " staged inventory bind", staged);
				Require(True(staged, "ok") && True(staged, "answered"), "could not stage toggleinventory down");
				var inputAfter = await InputStateAsync(url, token).ConfigureAwait(false);
				context.Read(role + " input after inventory bind", inputAfter);
				Require(Property(inputAfter, "keyDownAnswers").GetInt32() > keyDownAnswersBefore,
					"toggleinventory did not reach PlayerCamera.HandleInput");
				context.Read(role + " native close",
					await AwaitAsync(() => ProbeAsync(url, "read", items, token), Closed, "the inventory bind did not close the remote panel", token).ConfigureAwait(false));
			}
			catch (AssertionException)
			{
				context.Read(role + " input after close failure", await InputStateAsync(url, token).ConfigureAwait(false));
				throw;
			}
			finally
			{
				using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await StageBindAsync(url, "toggleinventory", "up", release.Token).ConfigureAwait(false);
			}
		}

		async Task<JsonElement?> InputStateAsync(string url, CancellationToken token)
		{
			var reading = await RecipeAsync(url, "native-input-state", token).ConfigureAwait(false);
			Require(True(reading, "ok"), "could not inspect the inventory bind: " + Raw(reading));
			return reading;
		}

		async Task ClickAsync(string url, string control, CancellationToken token) =>
			Require(True(await context.Session.ActionAsync(url, "click", token, ("-Control", control)).ConfigureAwait(false), "ok"), "the driver could not click " + control);

		async Task StageBindAsync(string url, string bind, string action, CancellationToken token) =>
			Require(True(await RecipeAsync(url, "stage-bind", token, ("bind", bind), ("action", action)).ConfigureAwait(false), "ok"), "could not stage " + bind + " " + action);

		async Task AimAsync(string url, JsonElement? point, CancellationToken token) =>
			Require(True(await RecipeAsync(url, "virtual-input", token, ("mode", "move"), ("x", Raw(Property(point, "x"))),
				("y", Raw(Property(point, "y"))), ("button", "0")).ConfigureAwait(false), "ok"), "could not stage the native pointer");

		Task<JsonElement?> ScreenCenterAsync(string url, Items items, CancellationToken token) => ProbeAsync(url, "center", items, token);

		Task<JsonElement?> ProbeAsync(string url, string mode, Items items, CancellationToken token, string wanted = "0", string zoom = "0") =>
			RecipeAsync(url, "nested-backpack", token, ("mode", mode), ("outer", items.Outer), ("inner", items.Inner), ("sibling", items.Sibling), ("wanted", wanted), ("zoom", zoom));

		Task<JsonElement?> RecipeAsync(string url, string name, CancellationToken token, params (string Key, string Value)[] args) =>
			context.Session.RecipeAtAsync(url, name, args.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), token);
	}

	private sealed record Items(string Outer, string Inner, string Sibling);

	internal static bool CenteredHit(JsonElement? reading, string wanted) => True(reading, "ok")
		&& Text(reading, "hit") == wanted && Text(reading, "drag") == "0"
		&& Property(reading, "offset") is { ValueKind: JsonValueKind.Number } offset && offset.GetDouble() is >= 0 and <= 6;

	internal static bool TopEdgeReachable(JsonElement? state)
	{
		if (!True(state, "contained") || Property(state, "edge").GetSingle() is < 0.77f or > 0.91f)
		{
			return false;
		}

		// InvButton.Overlaps accepts the outer 281 UI units. The pack keeps eight more units clear.
		var scale = Property(state, "uiScale").GetSingle();
		var height = Property(state, "height").GetSingle();
		var y = Property(state, "anchorY").GetSingle();
		var target = Property(state, "targetY").GetSingle();
		var radius = 281f * scale;
		var expected = Math.Min(target, Math.Max(height / 2f, height - 289f * scale));
		return scale > 0 && y >= radius - 1f && y + radius <= height + 1f && Math.Abs(y - expected) < 2f;
	}

	private static bool HasNativeFixture(JsonElement? reading) => True(reading, "ok") && True(reading, "carried")
		&& True(reading, "nested") && True(reading, "siblingInside") && True(reading, "conscious") && Text(reading, "innerCount") == "0";

	private static bool Closed(JsonElement? state) => Text(state, "focused") == "0" && IsBoolean(state, "radial", false)
		&& IsBoolean(state, "panel", false) && Text(state, "container") == "0" && HasSlots(state, []);

	private static bool HasControl(JsonElement? state, string wanted) => Property(state, "controls") is { ValueKind: JsonValueKind.Array } controls
		&& controls.EnumerateArray().Any(control => control.GetString() == wanted);

	private static bool HasSlots(JsonElement? state, string[] expected) => Property(state, "slots") is { ValueKind: JsonValueKind.Array } slots
		&& slots.EnumerateArray().Select(slot => slot.GetString() ?? "").Order(StringComparer.Ordinal)
			.SequenceEqual(expected.Order(StringComparer.Ordinal));

	private static async Task<JsonElement?> AwaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, string reason, CancellationToken cancellationToken)
	{
		// Native close must cross .05; in the slow fixture 56 frames reached
		// .059 after ten wall seconds. Leave time between evaluator calls.
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
		var clock = Stopwatch.StartNew();
		JsonElement? last;
		do
		{
			last = await read().ConfigureAwait(false);
			if (ready(last))
			{
				return last;
			}
		} while (clock.Elapsed < TimeSpan.FromSeconds(22) && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		throw new AssertionException(reason + ": " + Raw(last));
	}

	private static JsonElement Property(JsonElement? reading, string name) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : default;

	private static bool True(JsonElement? reading, string name) => IsBoolean(reading, name, true);

	private static bool IsBoolean(JsonElement? reading, string name, bool expected) =>
		Property(reading, name).ValueKind == (expected ? JsonValueKind.True : JsonValueKind.False);

	private static string Text(JsonElement? reading, string name) => Property(reading, name) switch
	{
		{ ValueKind: JsonValueKind.String } text => text.GetString() ?? "",
		{ ValueKind: JsonValueKind.Number } number => number.GetRawText(),
		_ => "",
	};

	private static string Raw(JsonElement? reading) => reading is { ValueKind: not JsonValueKind.Undefined } value ? value.GetRawText() : "null";

	private static void Require(bool condition, string reason)
	{
		if (!condition)
		{
			throw new AssertionException(reason);
		}
	}
}
