using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Keep one native remote panel open through a middle removal and a reorder of the same instances.</summary>
internal sealed class RemoteBackpackRefreshCase : AcceptanceCase
{
	public override string Name => "remote-backpack-refresh";

	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override CaseCost Cost => CaseCost.NewWorld;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		Require(members.Length == 1, "the run does not have exactly one member: " + members.Length);
		context.UseMember(members[0]);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		var hostState = await context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
		var hostId = Text(hostState, "steamId");
		Require(hostId is not ("" or "0"), "missing host ID: " + Raw(hostState));
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		var clear = await context.RecipeAsync("clear-carried", cancellationToken, ("slots", "6")).ConfigureAwait(false);
		Require(True(clear, "ok"), "could not free the host's slots: " + Raw(clear));
		var bag = await ProvideAsync("trashbag").ConfigureAwait(false);
		var first = await ProvideAsync("bandage").ConfigureAwait(false);

		var completed = false;
		try
		{
			// Wait for the clone to acquire the bag marker. Once OpenContainer runs, all reads are passive.
			await AwaitAsync(() => ViewAsync("open", cancellationToken), state => True(state, "ok"),
				"could not open the host's bag " + bag, cancellationToken).ConfigureAwait(false);
			await ExpectWindowAsync("empty bag", []).ConfigureAwait(false);
			await MoveAsync("load", first, [first]).ConfigureAwait(false);
			var second = await ProvideAsync("bandage").ConfigureAwait(false);
			Require(first != second, "both bandages have ID " + first);
			await MoveAsync("load", second, [first, second]).ConfigureAwait(false);
			var third = await ProvideAsync("bandage").ConfigureAwait(false);
			Require(third != first && third != second, "third bandage reused an existing ID");
			await MoveAsync("load", third, [first, second, third]).ConfigureAwait(false);
			await MoveAsync("unload", second, [first, third]).ConfigureAwait(false);
			await MoveAsync("reorder", first, [third, first]).ConfigureAwait(false);
			completed = true;
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			try
			{
				var closed = await ViewAsync("close", cleanup.Token).ConfigureAwait(false);
				Require(True(closed, "ok"), "could not close the member's panel: " + Raw(closed));
			}
			catch (Exception exception) when (!completed)
			{
				context.Note("closing the member's panel also failed: " + exception.Message);
			}
		}

		async Task<string> ProvideAsync(string type)
		{
			var provided = await context.RecipeAsync("item-provide", cancellationToken, ("mode", "create"), ("type", type)).ConfigureAwait(false);
			var id = Text(provided, "instanceId");
			Require(True(provided, "ok") && True(provided, "onBody") && id is not ("" or "0"),
				"could not put a registered " + type + " in the host's hand: " + Raw(provided));
			return id;
		}

		Task<JsonElement?> ViewAsync(string mode, CancellationToken token) => context.MemberRecipeAsync("remote-view-items", token,
			("mode", mode), ("target", hostId), ("container", bag), ("item", "0"));

		async Task ExpectWindowAsync(string step, string[] expected)
		{
			var panel = await AwaitAsync(() => ViewAsync("read", cancellationToken), state =>
				True(state, "ok") && True(state, "open") && True(state, "panel") && Text(state, "focused") == hostId
				&& Text(state, "container") == bag && Property(state, "scale") is { ValueKind: JsonValueKind.Number } scale
				&& scale.GetSingle() >= 0.98f && Text(state, "buttons") == expected.Length.ToString(CultureInfo.InvariantCulture)
				&& True(state, "compact") && HasItems(state, "window", expected), $"the open window for {bag} did not show {step}", cancellationToken).ConfigureAwait(false);
			context.Read("member panel after " + step, panel);
		}

		async Task MoveAsync(string mode, string item, string[] expected)
		{
			var step = mode + " " + item;
			var suffix = $" in container {bag}.";
			var trace = $"[SlotPop] popped item {item}" + suffix;
			var before = PopCount(await context.MemberLogTailAsync(suffix, 1, cancellationToken).ConfigureAwait(false));
			var owner = await context.RecipeAsync("remote-view-items", cancellationToken,
				("mode", mode), ("target", hostId), ("container", bag), ("item", item)).ConfigureAwait(false);
			context.Read("host bag after " + step, owner);
			Require(True(owner, "ok") && HasItems(owner, "contents", expected), $"host could not {step} in bag {bag}: " + Raw(owner));
			await ExpectWindowAsync(step, expected).ConfigureAwait(false);
			var after = await AwaitAsync(() => context.MemberLogTailAsync(suffix, 1, cancellationToken),
				log => mode != "load" || PopCount(log) > before, "missing member animation event " + trace, cancellationToken).ConfigureAwait(false);
			context.Read("member slot pop after " + step, after);
			Require(PopCount(after) == before + (mode == "load" ? 1 : 0)
				&& (mode != "load" || Text(after, "line0").Contains(trace, StringComparison.Ordinal)),
				"unexpected member animation after " + step + ": " + Raw(after));
		}
	}

	private static async Task<JsonElement?> AwaitAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, string reason, CancellationToken cancellationToken)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var elapsed = Stopwatch.StartNew();
		JsonElement? last;
		do
		{
			last = await read().ConfigureAwait(false);
			if (ready(last))
			{
				return last;
			}
		} while (elapsed.Elapsed < TimeSpan.FromSeconds(15) && await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		throw new AssertionException(reason + ": " + Raw(last));
	}

	private static int PopCount(JsonElement? result) =>
		int.TryParse(Text(result, "count"), CultureInfo.InvariantCulture, out var count) && count >= 0
			? count : throw new AssertionException("could not read the member's log: " + Raw(result));

	private static bool HasItems(JsonElement? state, string key, string[] expected) => Property(state, key) is { ValueKind: JsonValueKind.Array } items
		&& items.EnumerateArray().Select(item => item.GetString() ?? "").SequenceEqual(expected);

	private static JsonElement Property(JsonElement? reading, string name) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out var property) ? property : default;

	private static bool True(JsonElement? reading, string name) => Property(reading, name).ValueKind == JsonValueKind.True;

	private static string Text(JsonElement? reading, string name) => Property(reading, name).ToString();

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
