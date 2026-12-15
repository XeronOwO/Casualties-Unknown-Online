using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use a real trader and a carried container through the native interaction bind.</summary>
internal sealed class TraderBackpackCase : AcceptanceCase
{
	public override Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) =>
		LayerStaging.EnsureTraderAsync(context, cancellationToken);

	public override string Name => "trader-backpack";

	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		await Task.WhenAll(context.Session.CloseWindowAsync(context.Session.HostUrl, cancellationToken),
			context.Session.CloseWindowAsync(context.Session.MemberUrl, cancellationToken)).ConfigureAwait(false);
		var closed = await Task.WhenAll(context.RecipeAsync("close-wound-view", cancellationToken),
			context.MemberRecipeAsync("close-wound-view", cancellationToken)).ConfigureAwait(false);
		Require(closed.All(state => True(state, "ok")), "could not close the previous native panels");
		var clear = await context.RecipeAsync("clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
		Require(True(clear, "ok"), "could not clear the host's slots: " + Raw(clear));
		var bag = await ProvideAsync("trashbag").ConfigureAwait(false);
		var contents = await ProvideAsync("bandage").ConfigureAwait(false);
		var loaded = await context.RecipeAsync("remote-view-items", cancellationToken, ("mode", "load"), ("target", "0"),
			("container", bag), ("item", contents)).ConfigureAwait(false);
		Require(True(loaded, "ok"), "could not prepare the carried bag: " + Raw(loaded));
		var placed = await context.RecipeAsync("trader-use", cancellationToken, ("mode", "place")).ConfigureAwait(false);
		context.Read("host beside the trader", placed);
		Require(True(placed, "ok"), "no standing point in trade range: " + Raw(placed));

		try
		{
			await ProbeAsync("reset", cancellationToken).ConfigureAwait(false);
			await AimAsync("trader").ConfigureAwait(false);
			await RecordAsync("start", cancellationToken).ConfigureAwait(false);
			await PressAsync("iteminteract", s => True(s, "trade"), "the trader did not open").ConfigureAwait(false);
			var opened = await WaitAsync(s => True(s, "trade") && True(s, "ring"), "no docked inventory").ConfigureAwait(false);
			context.Read("trade after one press and release", opened);
			Require(True(opened, "armed") && Text(opened, "clicks") == "1" && False(opened, "crafting") && False(opened, "panel"),
				"opening the trade should play exactly one local click and show only the ring: " + Raw(opened));
			await ExpectCraftAsync(false).ConfigureAwait(false);
			await AimAsync("slot").ConfigureAwait(false);
			await PressAsync("iteminteract", s => Text(s, "drag") == bag, "the bag press missed its instance").ConfigureAwait(false);
			var panel = await WaitAsync(s => True(s, "trade") && True(s, "panel") && True(s, "close") && Text(s, "drag") == "0"
				&& Text(s, "bag") == bag && Text(s, "content") == contents, "the trade did not keep the requested bag visible").ConfigureAwait(false);
			context.Read("trade with the host's bag and bandage", panel);
			Require(False(panel, "ring") && False(panel, "crafting") && Text(panel, "clicks") == "2",
				"opening the bag should replace the ring and add one click: " + Raw(panel));
			await ExpectCraftAsync(false).ConfigureAwait(false);
			var member = await context.MemberRecipeAsync("trader-backpack", cancellationToken, ("mode", "read"), ("bag", "0")).ConfigureAwait(false);
			context.Read("member after both host clicks", member);
			Require(True(member, "armed") && Text(member, "clicks") == "0" && False(member, "trade"),
				"the member should have no trader menu or host UI clicks: " + Raw(member));
			await ProbeAsync("close-bag", cancellationToken).ConfigureAwait(false);
			context.Read("trade after the native close button", await WaitAsync(s => True(s, "trade") && True(s, "ring")
				&& False(s, "panel") && False(s, "close") && Text(s, "bag") == "0", "the trade ring did not return").ConfigureAwait(false));
			await ProbeAsync("close-trade", cancellationToken).ConfigureAwait(false);
			await ExpectCraftAsync(true).ConfigureAwait(false);
			await ProbeAsync("craft", cancellationToken).ConfigureAwait(false);
			await PressAsync("toggleinventory", s => True(s, "ring") && False(s, "trade") && False(s, "crafting"),
				"local inventory did not reopen after crafting").ConfigureAwait(false);
			await CheckEdgeAsync().ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			try
			{
				await context.RecipeAsync("virtual-input", cleanup.Token, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")).ConfigureAwait(false);
				await ProbeAsync("reset", cleanup.Token).ConfigureAwait(false);
			}
			finally
			{
				await RecordAsync("stop", cleanup.Token).ConfigureAwait(false);
			}
		}

		async Task<string> ProvideAsync(string type)
		{
			var reading = await context.RecipeAsync("item-provide", cancellationToken, ("mode", "create"), ("type", type)).ConfigureAwait(false);
			var id = Text(reading, "instanceId");
			Require(True(reading, "onBody") && id is not ("" or "0"), "could not prepare " + type + ": " + Raw(reading));
			return id;
		}

		async Task RecordAsync(string action, CancellationToken token)
		{
			var results = await Task.WhenAll(context.RecipeAsync("sound-log", token, ("mode", action), ("match", "click")),
				context.MemberRecipeAsync("sound-log", token, ("mode", action), ("match", "click"))).ConfigureAwait(false);
			Require(results.All(s => True(s, "ok")), "could not " + action + " both sound recorders");
		}

		async Task<JsonElement?> ProbeAsync(string mode, CancellationToken token)
		{
			var result = await context.RecipeAsync("trader-backpack", token, ("mode", mode), ("bag", bag)).ConfigureAwait(false);
			Require(True(result, "ok"), "could not perform " + mode + ": " + Raw(result));
			return result;
		}

		async Task ExpectCraftAsync(bool open)
		{
			var result = await ProbeAsync("craft", cancellationToken).ConfigureAwait(false);
			context.Read(open ? "craft after trade" : True(result, "panel") ? "craft while inspecting bag" : "craft during trade", result);
			Require(open ? True(result, "crafting") && False(result, "trade") : False(result, "crafting") && True(result, "trade"),
				"craft access disagreed with the trade state: " + Raw(result));
		}

		async Task AimAsync(string mode)
		{
			string? hitFrame = null;
			var hit = await WaitAsync(s =>
			{
				if (!True(s, "hit"))
				{
					hitFrame = null;
					return false;
				}

				hitFrame ??= Text(s, "frame");
				return Text(s, "frame") != hitFrame;
			}, "could not settle the pointer over the " + mode, mode).ConfigureAwait(false);
			context.Read("native hit on " + mode, hit);
		}

		async Task PressAsync(string bind, Func<JsonElement?, bool> ready, string reason)
		{
			try
			{
				var down = await context.RecipeAsync("stage-bind", cancellationToken, ("bind", bind), ("action", "down")).ConfigureAwait(false);
				Require(True(down, "ok"), "failed to press " + bind + ": " + Raw(down));
				await WaitAsync(ready, reason).ConfigureAwait(false);
			}
			finally
			{
				using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				var up = await context.RecipeAsync("stage-bind", release.Token, ("bind", bind), ("action", "up")).ConfigureAwait(false);
				Require(True(up, "ok"), "failed to release " + bind + ": " + Raw(up));
			}
		}

		async Task<JsonElement?> WaitAsync(Func<JsonElement?, bool> ready, string reason, string mode = "read")
		{
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			var elapsed = Stopwatch.StartNew();
			JsonElement? last;
			do
			{
				last = await context.RecipeAsync("trader-backpack", cancellationToken, ("mode", mode), ("bag", bag)).ConfigureAwait(false);
				if (ready(last) && True(last, "ok"))
				{
					return last;
				}

				if (mode != "read" && True(last, "ok") && False(last, "hit"))
				{
					var aim = await context.RecipeAsync("virtual-input", cancellationToken, ("mode", "move"),
						("x", Text(last, "x")), ("y", Text(last, "y")), ("button", "0")).ConfigureAwait(false);
					Require(True(aim, "ok"), "could not stage the pointer: " + Raw(aim));
				}
			} while (elapsed.Elapsed < TimeSpan.FromSeconds(20) && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

			throw new AssertionException(reason + ": " + Raw(last));
		}

		async Task CheckEdgeAsync()
		{
			var start = await ProbeAsync("read", cancellationToken).ConfigureAwait(false);
			try
			{
				var moved = await context.RecipeAsync("layer-panel-stage", cancellationToken, ("action", "floor")).ConfigureAwait(false);
				Require(True(moved, "ok"), "could not stage the layer edge: " + Raw(moved));
				var edge = await WaitAsync(s => True(s, "edge") && True(s, "ring") && False(s, "trade")
					&& Number(s, "bodyOffset") > 10 && Number(s, "offset") <= 1, "the edge inventory was not centred").ConfigureAwait(false);
				context.Read("host inventory and projected body offsets at the layer edge", edge);
			}
			finally
			{
				using var restore = new CancellationTokenSource(TimeSpan.FromSeconds(10));
				var back = await context.RecipeAsync("body-place", restore.Token, ("x", Text(start, "x")), ("y", Text(start, "y"))).ConfigureAwait(false);
				Require(True(back, "ok"), "could not leave the floor: " + Raw(back));
				if (False(start, "forceWalk"))
				{
					var reset = await context.RecipeAsync("layer-panel-stage", restore.Token, ("action", "restore-unrestricted")).ConfigureAwait(false);
					Require(True(reset, "ok"), "could not restore movement after leaving the floor: " + Raw(reset));
				}
			}
		}
	}

	private static JsonElement? Property(JsonElement? state, string name) => state is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(name, out var value) ? value : null;

	private static bool True(JsonElement? state, string name) => Property(state, name)?.ValueKind == JsonValueKind.True;

	private static bool False(JsonElement? state, string name) => Property(state, name)?.ValueKind == JsonValueKind.False;

	private static double? Number(JsonElement? state, string name) => Property(state, name)?.GetDouble();

	private static string Text(JsonElement? state, string name) => Property(state, name)?.ToString() ?? "";

	private static string Raw(JsonElement? state) => state?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
