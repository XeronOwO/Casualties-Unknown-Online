using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.SaveContinueCycle;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class PlaceStructureCase : AcceptanceCase
{
	private static readonly string[] ExpectedStructures =
	[
		"casualties_unknown:biocontainer",
		"casualties_unknown:brickloot",
		"casualties_unknown:cratepod",
		"casualties_unknown:crystalspawnplatform",
		"casualties_unknown:lifepod",
		"casualties_unknown:lifepodcollapsed",
		"casualties_unknown:longcorridor",
		"casualties_unknown:medicalbuilding",
		"casualties_unknown:minipod",
		"casualties_unknown:restspot",
		"casualties_unknown:steelbridge",
		"casualties_unknown:steelthing",
		"casualties_unknown:woodcross",
		"casualties_unknown:woodhorizontal",
	];

	public override string Name => "place-structure";

	public override CaseCost Cost => CaseCost.NewWorld;

	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var session = context.Session;
		var host = session.HostUrl;
		var member = session.MemberUrl;
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		context.Note(await session.BringTheMemberBesideTheHostAsync(Name, cancellationToken).ConfigureAwait(false));
		await Task.WhenAll(session.CloseWindowAsync(host, cancellationToken), session.CloseWindowAsync(member, cancellationToken)).ConfigureAwait(false);

		var catalog = await RecipeAsync(host, "catalog", "", "", 0, 0, cancellationToken).ConfigureAwait(false);
		context.Read("native structure catalog", catalog);
		Require(Boolean(catalog, "ok"), "the native structure catalog could not be read: " + Raw(catalog));
		var sites = catalog!.Value.GetProperty("sites").EnumerateArray().ToArray();
		Require(sites.Select(site => Text(site, "id")).SequenceEqual(ExpectedStructures),
			"the command catalog does not match the reviewed reusable native site list: " + Raw(catalog));
		foreach (var site in sites)
		{
			Require(Boolean(site, "loaded") && Boolean(site, "map")
				&& Integer(site, "tileCells") > 0 && Integer(site, "nonAir") > 0 && Integer(site, "invalid") == 0,
				"a listed structure has no complete usable native map: " + site.GetRawText());
			Require(GridAlignedMap(site),
				"a listed structure uses a rotated, scaled, or off-grid tilemap that cannot be copied safely: " + site.GetRawText());
		}

		var unknownReplayPaths = sites.SelectMany(site => site.GetProperty("contents").EnumerateArray()
			.Where(child => Boolean(child, "active") && Text(child, "replayPath") is not ("item-state" or "native-prefab" or "parent-structure-child" or "native-start-hook"))
			.Select(child => (Site: Text(site, "id"), Child: child))).ToArray();
		Require(unknownReplayPaths.Length == 0,
			"a native structure child has no peer replay path: "
			+ string.Join("; ", unknownReplayPaths.Select(entry => entry.Site + ":" + entry.Child.GetRawText())));
		var parentReplayedChildren = sites.SelectMany(site => site.GetProperty("contents").EnumerateArray()
			.Where(child => Boolean(child, "active") && Text(child, "replayPath") == "parent-structure-child")
			.Select(child => (Site: Text(site, "id"), Child: child))).ToArray();
		if (parentReplayedChildren.Length > 0)
		{
			context.Note("recreated non-addressable native helper entities from their parent structure resource: "
				+ string.Join(", ", parentReplayedChildren.Select(entry => entry.Site + "/" + Text(entry.Child, "id")
					+ "#" + Integer(entry.Child, "childIndex")).Distinct()));
		}

		var selected = sites.SingleOrDefault(site => Text(site, "id") == "casualties_unknown:biocontainer"
			&& Integer(site, "nonAir") > 0
			&& ActiveChildren(site).Any(child => Text(child, "kind") == "entity" && Text(child, "id").Length > 0 && Boolean(child, "openable"))
			&& ActiveChildren(site).Any(child => Text(child, "kind") == "entity" && Text(child, "replayPath") == "parent-structure-child"));
		Require(selected.ValueKind == JsonValueKind.Object,
			"the reviewed representative with openable buildings and a parent-replayed helper is unavailable");
		var structureId = Text(selected, "id");
		var buildingId = ActiveChildren(selected)
			.First(child => Text(child, "kind") == "entity" && Text(child, "id").Length > 0 && Boolean(child, "openable"))
			.GetProperty("id").GetString() ?? "";
		Require(buildingId.Length > 0, "the selected native building has no entity id: " + selected.GetRawText());
		context.Note("selected " + structureId + " with openable building " + buildingId
			+ " and a parent-replayed helper");

		var fit = await RecipeAsync(host, "fit", structureId, buildingId, 0, 0, cancellationToken).ConfigureAwait(false);
		context.Read("clear placement", fit);
		Require(Boolean(fit, "ok"), "no clear in-layer location was found for " + structureId + ": " + Raw(fit));
		var originX = Integer(fit, "originX");
		var originY = Integer(fit, "originY");
		var worldX = Number(fit, "worldX");
		var worldY = Number(fit, "worldY");
		var point = string.Format(CultureInfo.InvariantCulture, "{0:R},{1:R}", worldX, worldY);
		var line = "/place structure " + structureId + " " + point;
		var placed = await Command(line, cancellationToken).ConfigureAwait(false);
		Require(Text(placed, "key") == "place.answer.placed", "the host did not place the requested native structure: " + Raw(placed));

		var hostPlaced = await WaitForCompleteAsync(host, structureId, buildingId, originX, originY, "host placement", cancellationToken).ConfigureAwait(false);
		var memberPlaced = await WaitForCompleteAsync(member, structureId, buildingId, originX, originY, "member placement", cancellationToken).ConfigureAwait(false);
		Require(Text(hostPlaced, "mapHash") == Text(memberPlaced, "mapHash"), "the placed foreground map differs between host and member");
		Require(ContentSignature(hostPlaced) == ContentSignature(memberPlaced), "the placed native contents differ between host and member");
		Require(Integer(hostPlaced, "placedStructures") == 1, "the host kernel does not retain exactly one current-layer placement fact before save: " + Raw(hostPlaced));

		var duplicate = await Command(line, cancellationToken).ConfigureAwait(false);
		Require(Text(duplicate, "key") == "place.answer.refused.occupied", "placing the same structure twice did not refuse the occupied footprint: " + Raw(duplicate));
		var hostAfterRefusal = await WaitForCompleteAsync(host, structureId, buildingId, originX, originY, "host refusal", cancellationToken).ConfigureAwait(false);
		var memberAfterRefusal = await WaitForCompleteAsync(member, structureId, buildingId, originX, originY, "member refusal", cancellationToken).ConfigureAwait(false);
		Require(Text(hostPlaced, "mapHash") == Text(hostAfterRefusal, "mapHash")
			&& ContentSignature(hostPlaced) == ContentSignature(hostAfterRefusal)
			&& Text(memberPlaced, "mapHash") == Text(memberAfterRefusal, "mapHash")
			&& ContentSignature(memberPlaced) == ContentSignature(memberAfterRefusal),
			"the refused duplicate changed the placed map or native contents");

		var healthBefore = await RecipeAsync(host, "health", structureId, buildingId, originX, originY, cancellationToken).ConfigureAwait(false);
		context.Read("building health before damage", healthBefore);
		Require(Boolean(healthBefore, "ok") && Number(healthBefore, "health") > 1,
			"the placed native building is missing or cannot be damaged: " + Raw(healthBefore));
		var damage = await RecipeAsync(host, "damage", structureId, buildingId, originX, originY, cancellationToken).ConfigureAwait(false);
		context.Read("host building damage", damage);
		Require(Boolean(damage, "ok") && Number(damage, "health") < Number(healthBefore, "health"),
			"the placed native building did not take host-side damage: " + Raw(damage));
		var damagedHealth = Number(damage, "health");
		var guestHealth = await WaitForHealthAsync(member, structureId, buildingId, originX, originY, damagedHealth, cancellationToken).ConfigureAwait(false);
		context.Read("member building damage", guestHealth);

		var itemSite = sites
			.Where(site => ActiveChildren(site).Any(child => Text(child, "kind") == "item" && Text(child, "replayPath") == "item-state"))
			.OrderBy(site => Integer(site, "tileCells"))
			.FirstOrDefault();
		Require(itemSite.ValueKind == JsonValueKind.Object, "the native catalog has no active structure item to verify");
		var itemStructureId = Text(itemSite, "id");
		var itemId = ActiveChildren(itemSite).First(child => Text(child, "kind") == "item").GetProperty("id").GetString() ?? "";
		Require(itemId.Length > 0, "the selected structure item has no native item id: " + itemSite.GetRawText());
		var itemFit = await RecipeAsync(host, "fit", itemStructureId, itemId, 0, 0, cancellationToken).ConfigureAwait(false);
		context.Read("clear item-bearing structure placement", itemFit);
		Require(Boolean(itemFit, "ok"), "no clear in-layer location was found for " + itemStructureId + ": " + Raw(itemFit));
		var itemOriginX = Integer(itemFit, "originX");
		var itemOriginY = Integer(itemFit, "originY");
		var itemPoint = string.Format(CultureInfo.InvariantCulture, "{0:R},{1:R}", Number(itemFit, "worldX"), Number(itemFit, "worldY"));
		var itemPlacedCommand = await Command("/place structure " + itemStructureId + " " + itemPoint, cancellationToken).ConfigureAwait(false);
		Require(Text(itemPlacedCommand, "key") == "place.answer.placed", "the host did not place an item-bearing native structure: " + Raw(itemPlacedCommand));
		var hostItemPlaced = await WaitForCompleteAsync(host, itemStructureId, itemId, itemOriginX, itemOriginY, "host item-bearing placement", cancellationToken).ConfigureAwait(false);
		var memberItemPlaced = await WaitForCompleteAsync(member, itemStructureId, itemId, itemOriginX, itemOriginY, "member item-bearing placement", cancellationToken).ConfigureAwait(false);
		Require(Text(hostItemPlaced, "mapHash") == Text(memberItemPlaced, "mapHash")
			&& ContentSignature(hostItemPlaced) == ContentSignature(memberItemPlaced),
			"the item-bearing native structure differs between host and member");
		Require(Integer(hostItemPlaced, "placedStructures") == 2,
			"the host kernel does not retain both current-layer placement facts before save: " + Raw(hostItemPlaced));
		Require(hostItemPlaced.GetProperty("contents").EnumerateArray()
			.Any(child => Text(child, "kind") == "item" && Text(child, "id") == itemId && Integer(child, "actual") == 1),
			"the native structure item did not materialize on the host: " + Raw(hostItemPlaced));

		var continued = await ContinueWithMemberAtMenuAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note("restored " + continued);
		var hostState = await session.ActionAsync(host, "state", cancellationToken).ConfigureAwait(false);
		var runId = UInt64(hostState, "runId");
		Require(runId != 0 && Boolean(hostState, "inWorld"), "the host did not return to the saved world: " + Raw(hostState));
		var join = await session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		context.Note(join);
		var joined = await session.WaitUntilAsync(member,
			state => Text(state, "role") == "Guest" && Boolean(state, "inWorld") && UInt64(state, "runId") == runId,
			TimeSpan.FromSeconds(45), cancellationToken).ConfigureAwait(false);
		Require(Text(joined, "role") == "Guest" && Boolean(joined, "inWorld") && UInt64(joined, "runId") == runId,
			"the member did not late-join the restored run: " + Raw(joined));
		if (Text(joined, "steamId") is { Length: > 0 } joinedId)
		{
			context.UseMember(joinedId);
		}

		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var hostRestored = await WaitForCompleteAsync(host, structureId, buildingId, originX, originY, "host continue", cancellationToken).ConfigureAwait(false);
		var memberRestored = await WaitForCompleteAsync(member, structureId, buildingId, originX, originY, "member late join", cancellationToken).ConfigureAwait(false);
		var hostItemRestored = await WaitForCompleteAsync(host, itemStructureId, itemId, itemOriginX, itemOriginY, "host item-bearing continue", cancellationToken).ConfigureAwait(false);
		var memberItemRestored = await WaitForCompleteAsync(member, itemStructureId, itemId, itemOriginX, itemOriginY, "member item-bearing late join", cancellationToken).ConfigureAwait(false);
		Require(Text(hostPlaced, "mapHash") == Text(hostRestored, "mapHash")
			&& Text(memberPlaced, "mapHash") == Text(memberRestored, "mapHash")
			&& Text(hostItemPlaced, "mapHash") == Text(hostItemRestored, "mapHash")
			&& Text(memberItemPlaced, "mapHash") == Text(memberItemRestored, "mapHash"),
			"the authored structure map did not survive save/continue or late join");
		Require(Integer(hostRestored, "placedStructures") == 2, "Continue did not restore both current-layer placement facts: " + Raw(hostRestored));
		Require(ContentSignature(hostPlaced) == ContentSignature(hostRestored)
			&& ContentSignature(memberPlaced) == ContentSignature(memberRestored)
			&& ContentSignature(hostItemPlaced) == ContentSignature(hostItemRestored)
			&& ContentSignature(memberItemPlaced) == ContentSignature(memberItemRestored),
			"native structure contents were lost or duplicated during save/continue or late join");
		var restoredHostHealth = await WaitForHealthAsync(host, structureId, buildingId, originX, originY, damagedHealth, cancellationToken).ConfigureAwait(false);
		var restoredMemberHealth = await WaitForHealthAsync(member, structureId, buildingId, originX, originY, damagedHealth, cancellationToken).ConfigureAwait(false);
		context.Read("host building after continue", restoredHostHealth);
		context.Read("member building after late join", restoredMemberHealth);

		async Task<JsonElement?> RecipeAsync(string endpoint, string mode, string id, string target, int x, int y,
			CancellationToken token)
		{
			var arguments = new (string Key, string Value)[]
			{
				("mode", mode), ("id", id), ("target", target),
				("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)),
			};
			return endpoint == host
				? await context.RecipeAsync("place-structure", token, arguments).ConfigureAwait(false)
				: await context.MemberRecipeAsync("place-structure", token, arguments).ConfigureAwait(false);
		}

		async Task<JsonElement> WaitForCompleteAsync(string endpoint, string id, string target, int x, int y, string phase,
			CancellationToken token)
		{
			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
			JsonElement? last = null;
			while (DateTime.UtcNow < deadline)
			{
				last = await RecipeAsync(endpoint, "probe", id, target, x, y, token).ConfigureAwait(false);
				if (Complete(last))
				{
					context.Read(phase, last);
					return last!.Value;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(250), token).ConfigureAwait(false);
			}

			throw new InvalidOperationException(phase + " did not converge to the complete structure: " + Raw(last));
		}

		async Task<JsonElement> WaitForHealthAsync(string endpoint, string id, string target, int x, int y, double expected,
			CancellationToken token)
		{
			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
			JsonElement? last = null;
			while (DateTime.UtcNow < deadline)
			{
				last = await RecipeAsync(endpoint, "health", id, target, x, y, token).ConfigureAwait(false);
				if (Boolean(last, "ok") && Math.Abs(Number(last, "health") - expected) < 0.001)
				{
					return last!.Value;
				}

				await Task.Delay(TimeSpan.FromMilliseconds(250), token).ConfigureAwait(false);
			}

			throw new InvalidOperationException("the native building health did not converge on " + endpoint + ": " + Raw(last));
		}

		async Task<JsonElement> Command(string commandLine, CancellationToken token)
		{
			var answer = await context.RecipeAsync("console-run", token, ("line", commandLine)).ConfigureAwait(false);
			context.Read("command " + commandLine.Split(' ')[1], answer);
			Require(Boolean(answer, "accepted") && Text(answer, "error").Length == 0,
				"the console could not execute " + commandLine + ": " + Raw(answer));
			return answer!.Value;
		}
	}

	private static IEnumerable<JsonElement> ActiveChildren(JsonElement site) => site.GetProperty("contents").EnumerateArray()
		.Where(child => Boolean(child, "active")
			&& (Text(child, "kind") != "entity" || Boolean(child, "replayable")));

	private static string ContentSignature(JsonElement probe) => string.Join(";", probe.GetProperty("contents").EnumerateArray()
		.Select(item => Text(item, "kind") + "|" + Text(item, "id") + "|" + Integer(item, "expected") + "|" + Integer(item, "actual"))
		.OrderBy(value => value, StringComparer.Ordinal));

	private static bool Complete(JsonElement? probe) => Boolean(probe, "ok")
		&& Integer(probe, "cells") > 0 && Integer(probe, "matches") == Integer(probe, "cells")
		&& probe!.Value.GetProperty("contents").EnumerateArray().All(item => Integer(item, "expected") == Integer(item, "actual"));

	private static bool GridAlignedMap(JsonElement site)
	{
		var mapOnRoot = Boolean(site, "mapOnRoot");
		var mapX = Number(site, "mapLocalX");
		var mapY = Number(site, "mapLocalY");
		return Near(Number(site, "rootRotationX"), 0) && Near(Number(site, "rootRotationY"), 0)
			&& Near(Number(site, "rootRotationZ"), 0) && Near(Number(site, "rootScaleX"), 1)
			&& Near(Number(site, "rootScaleY"), 1) && Near(Number(site, "rootScaleZ"), 1)
			&& Near(Number(site, "mapRotationX"), 0) && Near(Number(site, "mapRotationY"), 0)
			&& Near(Number(site, "mapRotationZ"), 0) && Near(Number(site, "mapScaleX"), 1)
			&& Near(Number(site, "mapScaleY"), 1) && Near(Number(site, "mapScaleZ"), 1)
			&& Near(Number(site, "mapLocalZ"), 0)
			&& (mapOnRoot || (Near(mapX, Math.Round(mapX)) && Near(mapY, Math.Round(mapY))));
	}

	private static bool Near(double value, double expected) => double.IsFinite(value) && Math.Abs(value - expected) < 0.001;

	private static bool Boolean(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var field) && field.ValueKind == JsonValueKind.True;

	private static int Integer(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var field) && field.TryGetInt32(out var number) ? number : 0;

	private static double Number(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var field) && field.TryGetDouble(out var number) ? number : double.NaN;

	private static ulong UInt64(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var field) && ulong.TryParse(field.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
			? number
			: 0UL;

	private static string Text(JsonElement? value, string property) => value is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var field) ? field.ToString() : string.Empty;

	private static string Raw(JsonElement? value) => value?.GetRawText() ?? "(null)";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}

}
