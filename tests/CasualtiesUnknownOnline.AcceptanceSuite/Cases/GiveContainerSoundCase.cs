using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The give's container half (ticket `1.0-give-container-sound-unread`): the game plays
/// <c>backpack1</c>/<c>backpack2</c> when an item moves out of or into a container
/// (`Body.PickUpItem`, reversing 1.0.2 `Body.cs:1467-1483`), and a cross-player give that names a
/// container destination is exactly that move. A body-slot give is silent natively, so the row
/// stages the container case only: the member carries a trash bag, the host gives a bandage into
/// it, and both one-shot recorders are armed for the clip before the give.
///
/// <para>
/// The row asks the two questions the ticket left open: does the transfer land inside the
/// container, and does the receiving client play the game's own clip for it. The recorders are read from
/// both sides and the failure names both lines, so a silent result says which side is silent
/// rather than only that something is wrong.
/// </para>
/// </summary>
internal sealed class GiveContainerSoundCase : AcceptanceCase
{
	public override string Name => "give-container-sound";

	/// <summary>The item the pair passed and the distance the receiving client was placed at.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position;

	public override CaseCost Cost => CaseCost.InRun;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The receiver's client performs the load into its own container, so it must stand beside
		// the giver and have the container on its body before the intent is sent.
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);
		await context.ClearMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var bagItem = await context.MemberRecipeAsync("item-provide", cancellationToken,
			("type", "trashbag"),
			("mode", "create")).ConfigureAwait(false);
		context.Read("member bag provided", bagItem);
		var containerId = Text(bagItem, "instanceId");
		Require(Boolean(bagItem, "onBody") && containerId.Length > 0 && containerId != "0",
			"the member's trash bag was not registered: " + Raw(bagItem));
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync("the container give", cancellationToken,
			allowCloseWithoutSight: false).ConfigureAwait(false));

		// Both recorders are armed before the gesture: the clip belongs to the move itself, and the
		// native rule plays it on the client whose container the item leaves or enters.
		var hostArmed = await context.RecipeAsync("sound-log", cancellationToken,
			("mode", "start"),
			("match", "backpack")).ConfigureAwait(false);
		var memberArmed = await context.MemberRecipeAsync("sound-log", cancellationToken,
			("mode", "start"),
			("match", "backpack")).ConfigureAwait(false);
		context.Note("recorders armed: host " + Raw(hostArmed) + " member " + Raw(memberArmed));
		// Start the drop after placement and recorder setup. The world simulation can
		// move an item out of reach while either setup call is still running.
		var spawnMark = AcceptanceLog.Mark(context.HostLogPath);
		var dropped = await context.RecipeAsync("item-drop", cancellationToken, ("type", "bandage"), ("height", "1")).ConfigureAwait(false);
		Require(Boolean(dropped, "created"), "the ground bandage was not created: " + Raw(dropped));
		var spawned = await AcceptanceLog.WaitAsync(context.HostLogPath, spawnMark,
			"[ItemSpawned] local bandage (id ", TimeSpan.FromSeconds(6), cancellationToken).ConfigureAwait(false);
		var itemId = Regex.Match(spawned ?? string.Empty, @"\(id ([0-9]+)\)").Groups[1].Value;
		Require(itemId.Length > 0, "the host did not log the new bandage's instance id: " + spawned);
		await WaitForBandageInReachAsync(context, itemId, cancellationToken).ConfigureAwait(false);

		var give = await context.RecipeAsync("give-probe", cancellationToken,
			("mode", "give-world-id"),
			("target", context.MemberId),
			("slot", "-1"),
			("container", containerId),
			("type", itemId)).ConfigureAwait(false);
		context.Read("give into the container", give);
		Require(Boolean(give, "ok"), "the give into the container was refused: " + Raw(give));

		JsonElement? memberBag;
		string memberLine;
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var deadline = Stopwatch.StartNew();
		do
		{
			memberBag = await context.MemberRecipeAsync("container-read", cancellationToken, ("mode", "local"), ("guest", "")).ConfigureAwait(false);
			memberLine = Text(await context.MemberRecipeAsync("sound-log", cancellationToken, ("mode", "read"), ("match", "backpack")).ConfigureAwait(false), "line");
			if (ContainsItem(memberBag, containerId, itemId) && HeardBackpackClip(memberLine))
			{
				break;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(8) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		var hostLine = Text(await context.RecipeAsync("sound-log", cancellationToken, ("mode", "read"), ("match", "backpack")).ConfigureAwait(false), "line");
		context.Read("member bag after", memberBag);
		context.Note("host heard the container give: " + hostLine);
		context.Note("member heard the container give: " + memberLine);
		Require(ContainsItem(memberBag, containerId, itemId), "the bandage did not enter the member's trash bag: " + Raw(memberBag));
		Require(HeardBackpackClip(memberLine), "the receiving client played no backpack clip: " + memberLine);
	}

	private static async Task WaitForBandageInReachAsync(CaseContext context, string itemId, CancellationToken cancellationToken)
	{
		using var samples = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var deadline = Stopwatch.StartNew();
		JsonElement? world;
		do
		{
			var body = await context.MemberRecipeAsync("body-read", cancellationToken).ConfigureAwait(false);
			var (x, y) = Position(body);
			world = await context.MemberRecipeAsync("item-world-read", cancellationToken,
				("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)),
				("radius", "7")).ConfigureAwait(false);
			if (Entries(world, "items").FirstOrDefault(item => Text(item, "id") == itemId) is { ValueKind: JsonValueKind.Object } bandage)
			{
				context.Read("member's bandage within reach", bandage);
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(6) && await samples.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException("the member did not see bandage " + itemId + " within seven units: " + Raw(world));
	}

	private static bool ContainsItem(JsonElement? bag, string containerId, string itemId) =>
		Entries(bag, "items").Any(item => Text(item, "id") == containerId
			&& Entries(item, "children").Any(child => Text(child, "id") == itemId));

	private static IEnumerable<JsonElement> Entries(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.Array
			? value.EnumerateArray()
			: Enumerable.Empty<JsonElement>();

	/// <summary>
	/// The game picks one of two clips (<c>backpack1</c>/<c>backpack2</c>, <c>PlayerCamera.PlayBackpackSound</c>'s
	/// <c>Random.Range(1, 3)</c>), so the recorder's line names one of them followed by the play time.
	/// </summary>
	private static bool HeardBackpackClip(string line) =>
		line.Contains("backpack1@", StringComparison.Ordinal) || line.Contains("backpack2@", StringComparison.Ordinal);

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

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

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
