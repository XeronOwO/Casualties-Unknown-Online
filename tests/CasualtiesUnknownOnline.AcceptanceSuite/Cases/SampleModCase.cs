using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The sample-mod row: content a mod registered reaches the game inside a CUO session. The example mod adds an
/// item (<c>example.dressing</c>) with its own limb action and a trophy item; this row grants the dressing on a
/// live body and drives the game's own limb-use entry, which is the path the mod's registered action runs on.
///
/// The chain read before the fixture: <c>tools/acceptance/recipes/item-provide.cs</c> creates a prefab by id
/// through the game's item registry; <c>limb-use.cs</c> resolves the held item and calls
/// <c>PlayerCamera.ApplyWoundItem</c>, which dispatches to the item's own limb action — for a mod item that is
/// the action the mod registered. A mod that failed to load shows up here as a missing prefab or an item the
/// game refuses to use.
/// </summary>
internal sealed class SampleModCase : AcceptanceCase
{
	public override string Name => "sample-mod";

	/// <summary>The sample item the row grants, uses and leaves in the body it was granted to.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.InRun;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var panels = await Task.WhenAll(CheckPanelAsync(context, false, cancellationToken), CheckPanelAsync(context, true, cancellationToken)).ConfigureAwait(false);
		context.Read("host example panel", panels[0]);
		context.Read("guest example panel", panels[1]);

		// A reused world can leave the host injured. Stage the wound before putting the
		// test items in hand, since the native impact can make the body drop them.
		var healed = await context.Session.ActionAsync(
			context.Session.HostUrl, "console", cancellationToken, ("-Text", "/heal @s")).ConfigureAwait(false);
		Require(Boolean(healed, "applied"), "the host could not prepare a healthy body: " + Raw(healed));

		var wound = await context.RecipeAsync("wound-seed", cancellationToken, ("limb", "2"), ("force", "140"), ("infection", "0")).ConfigureAwait(false);
		context.Read("mod treatment wound", wound);
		Require(Boolean(wound, "ok"), "the wound could not be seeded: " + Raw(wound));

		// A clean body so the bag's slots are known: drop the starting kit, then grant the mod's item.
		foreach (var type in new[] { "trashbag", "dogfood", "waterbottle" })
		{
			await context.RecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "drop")).ConfigureAwait(false);
		}

		var dressing = await context.RecipeAsync("item-provide", cancellationToken, ("type", "example.dressing"), ("mode", "create")).ConfigureAwait(false);
		context.Read("mod-item-granted", dressing);
		Require(Boolean(dressing, "ok"), "the example mod's item could not be created — the mod's item registry did not reach the game: " + Raw(dressing));
		Require(IsTrue(dressing, "onBody"), "the example mod's item was created but did not land on the body: " + Raw(dressing));

		Require(Text(dressing, "sprite") == "kit.dressing.png",
			"the granted dressing lost its authored recipe sprite: " + Raw(dressing));

		var trophy = await context.RecipeAsync("item-provide", cancellationToken, ("type", "example.trophy"), ("mode", "create")).ConfigureAwait(false);
		context.Read("mod-second-item", trophy);
		Require(Boolean(trophy, "ok"), "the mod's second item could not be created: " + Raw(trophy));

		await context.RecipeAsync("select-limb", cancellationToken, ("limb", "2")).ConfigureAwait(false);
		var before = await context.RecipeAsync("limb-bleeding", cancellationToken, ("limb", "2")).ConfigureAwait(false);
		var bleedBefore = ReadBleed(before, 2);
		Require(bleedBefore is > 0.01f, "the dressing needs an actively bleeding abdomen: " + Raw(before));
		var use = await context.RecipeAsync("limb-use", cancellationToken, ("type", "example.dressing"), ("mode", "use")).ConfigureAwait(false);
		context.Read("mod-item-used", use);
		Require(Boolean(use, "ok") && IsTrue(use, "actuallyUsable"),
			"the game refused the mod item's limb action: " + Raw(use));

		Require(Number(use, "limb") == 2f && Number(use, "condition") is >= 0.895f and <= 0.905f,
			"the dressing did not expend its expected condition on the abdomen: " + Raw(use));
		var after = await context.RecipeAsync("limb-bleeding", cancellationToken, ("limb", "2")).ConfigureAwait(false);
		var bleedAfter = ReadBleed(after, 2);
		Require(bleedAfter is >= 0f and <= 0.01f,
			$"the mod's dressing did not stop bleeding: {bleedBefore} -> {bleedAfter}");
		context.Note($"the sample dressing stopped the abdomen's bleed ({bleedBefore} -> {bleedAfter}) and used 0.1 condition");

		var items = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		var ids = Text(items, "ids");
		context.Read("body-items", items);
		Require(ids.Contains("example.", StringComparison.Ordinal),
			"the mod's items are not in the body's bag after the grants: " + Raw(items));

		context.Note("the example mod's item, its registry entry and its limb action are live inside a CUO session");
	}

	private static async Task<JsonElement?> CheckPanelAsync(CaseContext context, bool guest, CancellationToken token)
	{
		var url = guest ? context.Session.MemberUrl : context.Session.HostUrl;
		var before = await context.Session.ActionAsync(url, "state", token).ConfigureAwait(false);
		var hostId = Text(before, "hostId");
		Require(Boolean(before, "active") && hostId is not ("" or "0"), "the example needs a connected room");
		var previous = Text(before, "page");
		await context.Session.ActionAsync(url, "open-window", token).ConfigureAwait(false);
		try
		{
			await context.Session.ActionAsync(url, "click", token, ("-Control", "tab.mods")).ConfigureAwait(false);
			var state = await context.Session.WaitUntilAsync(url, s => Text(s, "page") == "Mods", TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
			Require(Text(state, "page") == "Mods", "the native Mods page did not open: " + state);
			var panel = guest ? await context.MemberRecipeAsync("sample-panel", token, ("role", "guest"), ("host", hostId)).ConfigureAwait(false)
				: await context.RecipeAsync("sample-panel", token, ("role", "host"), ("host", hostId)).ConfigureAwait(false);
			Require(Boolean(panel, "ok"), "expected the room on the Mods page and the embedded dressing icon in the recipe list: " + panel);
			return panel;
		}
		finally
		{
			if (previous.Length > 0 && previous != "Mods")
			{
				await context.Session.ActionAsync(url, "click", token, ("-Control", "tab." + previous.ToLowerInvariant())).ConfigureAwait(false);
			}
			if (!Boolean(before, "windowVisible"))
			{
				await context.Session.ActionAsync(url, "close-window", token).ConfigureAwait(false);
			}
		}
	}

	private static float? ReadBleed(JsonElement? reading, int index)
	{
		if (reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("limbs", out var limbs)
			&& limbs.ValueKind == JsonValueKind.Array)
		{
			foreach (var limb in limbs.EnumerateArray())
			{
				if (limb.TryGetProperty("i", out var i) && i.TryGetInt32(out var n) && n == index)
				{
					return Number(limb, "bleed");
				}
			}
		}

		return null;
	}

	private static float? Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value
		&& value.TryGetProperty(property, out var cell) && cell.ValueKind == JsonValueKind.Number
		&& cell.TryGetSingle(out var number) ? number : null;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var propertyValue)
		&& propertyValue.ValueKind == JsonValueKind.True;

	private static bool IsTrue(JsonElement? reading, string property) => Boolean(reading, property);

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var propertyValue)
			? propertyValue.ValueKind == JsonValueKind.String ? propertyValue.GetString() ?? string.Empty : propertyValue.ToString()
			: string.Empty;

	private static string Raw(JsonElement? reading) => reading?.ToString() ?? "(null)";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
