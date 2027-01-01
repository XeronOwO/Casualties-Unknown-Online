using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// From native trading distance, the fixture invokes the menu's native use call, then exercises the same
/// give and purchase methods as the buttons. An unaffordable purchase takes nothing; an affordable one
/// delivers one item to the buyer and spends exactly the native price.
/// </summary>
internal sealed class TraderCase : AcceptanceCase
{
	public override Task PrepareWorldAsync(CaseContext context, CancellationToken cancellationToken) =>
		LayerStaging.EnsureTraderAsync(context, cancellationToken);

	public override string Name => "trader";

	/// <summary>The purchase lands in the buyer's own body through the game's auto-pickup, container or hand slot.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var list = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "list"), ("index", "0"), ("type", "")).ConfigureAwait(false);
		context.Read("traders", list);
		Require(Boolean(list, "ok"), "the trader list was refused: " + Raw(list));
		Require(Number(list, "traderCount") >= 1, "no trader exists in this scene: " + Raw(list));
		Require(Number(list, "cheapestIndex") >= 0, "the trader stocks nothing the player can pay for: " + Raw(list));

		// Stage reach and invoke the use action. Leave trader selection to the game.
		var placed = await context.RecipeAsync("trader-use", cancellationToken, ("mode", "place")).ConfigureAwait(false);
		context.Read("native trade reach setup", placed);
		Require(Boolean(placed, "ok") && Number(placed, "distance") < 6, "no reachable standing point beside the trader: " + Raw(placed));
		var opened = await context.RecipeAsync("trader-use", cancellationToken, ("mode", "open")).ConfigureAwait(false);
		context.Read("after the use call", opened);
		Require(Boolean(opened, "ok"), "the trader refused its own use call: " + Raw(opened));
		Require(Boolean(opened, "menuOpen"), "the trader's own use call did not open the game's trade screen: " + Raw(opened));

		await CheckPanelAsync(context, cancellationToken);
		var cheapest = (int)Number(opened, "cheapestIndex");
		var price = Number(opened, "cheapestPrice");
		var credit = Number(opened, "valueGiven");

		if (credit < price)
		{
			// This attempt leaves the item and balance untouched but costs reputation.
			var refused = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "buy"), ("index", cheapest.ToString(CultureInfo.InvariantCulture)), ("type", "")).ConfigureAwait(false);
			context.Read("refused purchase", refused);
			Require(Boolean(refused, "ok"), "purchase attempt failed: " + Raw(refused));
			Require(Number(refused, "valueGiven") == credit, "a decline changed the balance: " + Raw(refused));
			Require(Math.Abs(Number(refused, "reputationBefore") - Number(refused, "reputation") - 2) < 0.01,
				"a decline must cost exactly two reputation: " + Raw(refused));
			await CheckPanelAsync(context, cancellationToken);
			Require(!Boolean(refused, "bought"), "the game sold an item the trader's own credit could not pay for: " + Raw(refused));
			Require(Number(refused, "afterCount") == Number(refused, "beforeCount"), "a refused purchase still put something in the bag: " + Raw(refused));
			Require(Number(refused, "stockAfter") == Number(refused, "stockBefore"), "a refused purchase still moved the trader's stock: " + Raw(refused));
		}

		// Hand the trader something so the credit can pay for the cheapest entry — the screen's own give.
		await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "create"), ("index", "0"), ("type", "trashbag")).ConfigureAwait(false);
		await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
		var gave = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "give"), ("index", "0"), ("type", "trashbag")).ConfigureAwait(false);
		context.Read("give", gave);
		Require(Boolean(gave, "ok") && Boolean(gave, "credited"), "the trader did not take the item the player handed over: " + Raw(gave));

		var afterGive = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "list"), ("index", "0"), ("type", "")).ConfigureAwait(false);
		await CheckPanelAsync(context, cancellationToken);
		var creditAfterGive = Number(afterGive, "valueGiven");
		Require(creditAfterGive > credit, $"the trader's credit did not grow from the give: {credit:0} -> {creditAfterGive:0}");

		var target = (int)Number(afterGive, "cheapestIndex");
		var targetPrice = Number(afterGive, "cheapestPrice");
		var stockBefore = Number(afterGive, "itemCount");

		var bought = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "buy"), ("index", target.ToString(CultureInfo.InvariantCulture)), ("type", "")).ConfigureAwait(false);
		context.Read("purchase", bought);
		Require(Boolean(bought, "bought"), $"the trader refused a purchase its own credit covered (credit {creditAfterGive:0}, price {targetPrice:0}): {Raw(bought)}");
		// The native purchase can replace a wearable without changing the total.
		// Read the new instance of this offer across slots, containers and wearables.
		var beforeIds = ItemIds(bought, "beforeIds");
		var type = bought!.Value.GetProperty("boughtType").GetString()!;
		var acquired = Array.Empty<string>();
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		for (var poll = 0; poll < 8; poll++)
		{
			var carried = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "carried"), ("index", "0"), ("type", type)).ConfigureAwait(false);
			acquired = [.. ItemIds(carried, "ids").Except(beforeIds)];
			if (acquired.Length != 0)
			{
				context.Read("purchased item on the buyer", carried);
				break;
			}

			await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
		}

		Require(acquired.Length == 1, $"the purchase gave the buyer {acquired.Length} new {type} instance(s), expected one: " + Raw(bought));
		Require(Number(bought, "stockAfter") == stockBefore - 1, $"the purchase did not take the entry out of the trader's stock: {stockBefore:0} -> {Number(bought, "stockAfter"):0}");
		// `valueGiven` on the reply is the credit the trade spent from, and `valueBefore` is what it was before the
		// purchase; the difference must be exactly the price the trader's own ItemPrice named.
		var spent = Number(bought, "valueBefore") - Number(bought, "valueGiven");
		Require(Math.Abs(spent - targetPrice) < 0.01, $"the purchase spent {spent:0.##} where the game's own price was {targetPrice:0.##}");
		await CheckPanelAsync(context, cancellationToken);
	}

	private static async Task CheckPanelAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var panel = await context.RecipeAsync("trade-drive", cancellationToken, ("mode", "panel"), ("index", "0"), ("type", "")).ConfigureAwait(false);
		context.Read("visible trader state", panel);
		Require(Boolean(panel, "ok"), "the panel does not match its trader: " + Raw(panel));
	}

	private static string[] ItemIds(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var values)
			&& values.ValueKind == JsonValueKind.Array
			? [.. values.EnumerateArray().Select(value => value.GetString()!)]
			: throw new AssertionException($"the reading has no item IDs '{property}': {Raw(reading)}");

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static double Number(JsonElement? reading, string property) => reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: throw new AssertionException($"the reading has no number '{property}': {Raw(reading)}");

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}




