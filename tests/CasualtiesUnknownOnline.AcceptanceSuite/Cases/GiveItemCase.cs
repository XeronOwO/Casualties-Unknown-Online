using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The give path a real drag performs: the host drops an item to the world, drags it onto the
/// teammate's body, and the receiving player's own client picks the world object up — so the item
/// ends in the member's inventory and leaves the world. A row from the items sweep
/// (`give-item-to-another-player`), read on the release build over the sandboxed IP-direct session.
/// </summary>
internal sealed class GiveItemCase : AcceptanceCase
{
	public override string Name => "give-item";

	/// <summary>The member takes a bandage, fills the other slots and replaces the bandage.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		await context.ClearMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		// An empty bag is not the same as a slot that can take one: an earlier medical row can leave the member
		// missing a limb, and a missing limb's slot reports `canPickUp false`, so the give lands nowhere (measured
		// 2026-11-22, `.acceptance/every-12`: filled 0 while the give answered ok). Healing restores what the game
		// can restore, and the reading below refuses the row if no slot opened up.
		var slots = await context.MemberRecipeAsync("item-provide", cancellationToken, ("mode", "slots"), ("type", string.Empty)).ConfigureAwait(false);
		context.Read("member-slots", slots);
		if (FreeSlot(slots) < 0)
		{
			await context.MemberRecipeAsync("native-heal", cancellationToken).ConfigureAwait(false);
			using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
			var deadline = Stopwatch.StartNew();
			do
			{
				slots = await context.MemberRecipeAsync("item-provide", cancellationToken, ("mode", "slots"), ("type", string.Empty)).ConfigureAwait(false);
			}
			while (FreeSlot(slots) < 0 && deadline.Elapsed < TimeSpan.FromSeconds(3) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
			context.Read("member-slots-after-heal", slots);
		}

		var slot = FreeSlot(slots);
		Require(slot >= 0, "the member's body has no slot a given item could land in: " + Raw(slots));
		var bandage = await GiveAsync(context, slot, "bandage", "0", cancellationToken).ConfigureAwait(false);

		// A second item of a different type exercises replacement even if the first can be combined.
		for (var fill = 0; fill < 8; fill++)
		{
			var carried = await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", "trashbag"), ("mode", "create")).ConfigureAwait(false);
			if (!Boolean(carried, "ok"))
			{
				break;
			}

			slots = await context.MemberRecipeAsync("item-provide", cancellationToken, ("mode", "slots"), ("type", string.Empty)).ConfigureAwait(false);
			if (FreeSlot(slots) < 0)
			{
				break;
			}
		}

		context.Read("member-slots-full", slots);
		Require(Boolean(slots, "ok") && FreeSlot(slots) < 0, "the member's bag could not be filled: " + Raw(slots));
		await GiveAsync(context, slot, "dogfood", bandage, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Whether the member's body reports a slot that could take an item: present, pickable and empty.
	/// </summary>
	/// <remarks>
	/// The item recipe answers <c>{"ok":true,"mode":"slots","count":6,"slots":[{"canPickUp":…,"holding":…}]}</c>; a limb
	/// the run amputated leaves its slot present but unpickable, and a give into that body lands nowhere.
	/// </remarks>
	private static int FreeSlot(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("slots", out var slots)
			|| slots.ValueKind != JsonValueKind.Array)
		{
			return -1;
		}

		foreach (var slot in slots.EnumerateArray())
		{
			if (slot.ValueKind == JsonValueKind.Object
				&& slot.TryGetProperty("canPickUp", out var pickable) && pickable.ValueKind == JsonValueKind.True
				&& slot.TryGetProperty("holding", out var holding) && holding.ValueKind == JsonValueKind.False)
			{
				return slot.GetProperty("slot").GetInt32();
			}
		}

		return -1;
	}

	private static (double X, double Y) Position(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("localBody", out var body)
			|| body.ValueKind != JsonValueKind.Object
			|| !body.TryGetProperty("positionX", out var x)
			|| !body.TryGetProperty("positionY", out var y)
			|| x.ValueKind != JsonValueKind.Number
			|| y.ValueKind != JsonValueKind.Number)
		{
			return (0, 0);
		}

		return (x.GetDouble(), y.GetDouble());
	}

	private static async Task<string> GiveAsync(CaseContext context, int slot, string type, string occupant, CancellationToken cancellationToken)
	{
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("the give of " + type, cancellationToken,
			allowCloseWithoutSight: false).ConfigureAwait(false));
		var mark = AcceptanceLog.Mark(context.HostLogPath);
		var dropped = await context.RecipeAsync("item-drop", cancellationToken, ("type", type), ("height", "1")).ConfigureAwait(false);
		Require(Boolean(dropped, "created"), "the ground item was not created: " + Raw(dropped));
		var spawned = await AcceptanceLog.WaitAsync(context.HostLogPath, mark,
			"[ItemSpawned] local " + type + " (id ", TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
		var id = Regex.Match(spawned ?? string.Empty, @"\(id ([0-9]+)\)").Groups[1].Value;
		Require(id.Length > 0 && id != "0" && id != occupant, "no unique ground item was registered: " + spawned);
		var (x, y) = Position(await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false));
		var slotText = slot.ToString(CultureInfo.InvariantCulture);
		await WaitForWorldItemAsync(context, x, y, id, cancellationToken).ConfigureAwait(false);

		var give = await context.RecipeAsync("give-probe", cancellationToken,
			("mode", "give-world-id"), ("target", context.MemberId), ("slot", slotText), ("container", "0"), ("type", id)).ConfigureAwait(false);
		context.Read("give-" + type, give);
		Require(Boolean(give, "ok") && Text(give, "instanceId") == id && Text(give, "occupantId") == occupant,
			$"the give from {id} to slot {slot} holding {occupant} was refused or misdirected: " + Raw(give));

		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var deadline = Stopwatch.StartNew();
		JsonElement? bag;
		do
		{
			bag = await context.MemberRecipeAsync("container-read", cancellationToken, ("mode", "local"), ("guest", "")).ConfigureAwait(false);
			if (Items(bag).Count(item => Text(item, "id") == id && Text(item, "slot") == slotText) == 1
				&& (occupant == "0" || !Items(bag).Any(item => Text(item, "id") == occupant)))
			{
				context.Read("member-bag-after-" + type, bag);
				if (occupant != "0")
				{
					await WaitForWorldItemAsync(context, x, y, occupant, cancellationToken, id).ConfigureAwait(false);
				}
				return id;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(6) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException($"the member did not place {id} in slot {slot}: " + Raw(bag));
	}

	private static async Task WaitForWorldItemAsync(CaseContext context, double x, double y, string id, CancellationToken cancellationToken, string? pickedUp = null)
	{
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var deadline = Stopwatch.StartNew();
		JsonElement? world;
		do
		{
			// Check the member's reach before pickup and the host's ground projection after replacement.
			var args = new[] { ("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)), ("radius", "7") };
			world = pickedUp == null
				? await context.MemberRecipeAsync("item-world-read", cancellationToken, args).ConfigureAwait(false)
				: await context.RecipeAsync("item-world-read", cancellationToken, args).ConfigureAwait(false);
			if (Items(world).Count(item => Text(item, "id") == id) == 1 && !Items(world).Any(item => Text(item, "id") == pickedUp))
			{
				context.Read(pickedUp == null ? "member-in-reach-" + id : "host-ground-after-replacement", world);
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(6) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException($"expected ground item {id} near the member after picking up {pickedUp}: " + Raw(world));
	}

	private static IEnumerable<JsonElement> Items(JsonElement? reading) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
			? items.EnumerateArray() : Enumerable.Empty<JsonElement>();

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value) ? value.ToString() : string.Empty;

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

