using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// A host's kill reaches the member's own copy of the world: the host picks a live animal it can hit without
/// standing in the blast, then kills it with the game's own explosion. The member must lose that exact
/// network identity and its native instance, and its scene count must fall.
/// </summary>
internal sealed class EnemyKillCase : AcceptanceCase
{
	private const double SafeBodyDistance = 2.0;

	public override string Name => "enemy-kill";

	/// <summary>The wounds the kill test's own hits leave on the bodies it drives.</summary>
	public override CaseLeftovers Leaves => CaseLeftovers.Body;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForCustodyAsync(cancellationToken).ConfigureAwait(false);

		var scene = await context.RecipeAsync("enemy-scene", cancellationToken).ConfigureAwait(false);
		context.Read("host scene", scene);

		var target = PickAnimal(scene);
		Require(target is not null,
			"no animal stands beyond the blast's body radius, so the row would hurt the host: " + Raw(scene));

		// Positions change between probes. Bridge the two local Unity instances through the host ID.
		var pair = await Task.WhenAll(
			context.RecipeAsync("enemy-scene-identities", cancellationToken),
			context.MemberRecipeAsync("enemy-scene-identities", cancellationToken)).ConfigureAwait(false);
		var hostTarget = Animals(pair[0]).EnumerateArray().SingleOrDefault(a => a.GetProperty("iid").GetInt32() == target!.Value.Iid);
		Require(hostTarget.ValueKind == JsonValueKind.Object, "the selected host animal disappeared before the blast");
		var sharedId = hostTarget.GetProperty("id").GetString();
		Require(!string.IsNullOrEmpty(sharedId), "the selected host animal has no network identity");
		var copies = Animals(pair[1]);
		var before = copies.GetArrayLength();
		var memberTarget = copies.EnumerateArray().SingleOrDefault(a => a.GetProperty("id").GetString() == sharedId);
		Require(memberTarget.ValueKind == JsonValueKind.Object && memberTarget.GetProperty("prefab").GetString() == target!.Value.Id,
			$"the member did not bind the selected host enemy {sharedId} to its native prefab");
		var memberInstance = memberTarget.GetProperty("iid").GetInt32();
		context.Read("host target", hostTarget);
		context.Read("member target", memberTarget);

		// The game's own explosion rolls `structuralDamage * Random.Range(0f, 2f)` once per
		// blast (WorldGeneration.cs:5449 in the 1.0.2 decompile), so a single 1000-damage blast
		// leaves a healthy animal alive whenever the roll is low. The row repeats the game's
		// own explosion until the animal dies, bounded so a blast that never connects still
		// fails; each call re-reads the animal by iid, so it hits wherever the animal now is.
		JsonElement? blast = null;
		double? healthAfter = null;
		var blasts = 0;
		for (var attempt = 0; attempt < 12 && healthAfter is not <= 0; attempt++)
		{
			blast = await context.RecipeAsync("enemy-blast", cancellationToken,
				("prefab", target!.Value.Id),
				("damage", "1000"),
				("range", "0.5"),
				("iid", target.Value.Iid.ToString(CultureInfo.InvariantCulture))).ConfigureAwait(false);
			Require(Boolean(blast, "ok"), "the host's blast could not be placed: " + Raw(blast));
			healthAfter = Number(blast, "healthAfter");
			blasts++;
		}

		context.Read("blast", blast);
		context.Note("blasts until the kill: " + blasts + " (health after the last: " + healthAfter + ")");
		Require(healthAfter is <= 0, "the host's blast did not kill the animal after " + blasts + " blast(s): " + Raw(blast));

		// An unrelated despawn or an unbound native copy must not satisfy the removal check.
		var after = before;
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var deadline = Stopwatch.StartNew();
		do
		{
			var remaining = Animals(await context.MemberRecipeAsync("enemy-scene-identities", cancellationToken).ConfigureAwait(false));
			after = remaining.GetArrayLength();
			if (after < before && !remaining.EnumerateArray().Any(a => a.GetProperty("id").GetString() == sharedId
				|| a.GetProperty("iid").GetInt32() == memberInstance))
			{
				context.Note($"member lost {sharedId} and instance {memberInstance}; count {before} -> {after}");
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(10) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
		throw new AssertionException($"member removal not confirmed for {sharedId}, instance {memberInstance}; count {before} -> {after}");
	}

	/// <summary>The nearest animal that stands outside the blast's own body radius.</summary>
	private static (string Id, int Iid, double Distance)? PickAnimal(JsonElement? scene)
	{
		if (scene is not { ValueKind: JsonValueKind.Object } root
			|| !root.TryGetProperty("animals", out var animals)
			|| animals.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		(string Id, int Iid, double Distance)? best = null;
		foreach (var animal in animals.EnumerateArray())
		{
			if (animal.ValueKind != JsonValueKind.Object
				|| !animal.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String
				|| !animal.TryGetProperty("iid", out var iid) || iid.ValueKind != JsonValueKind.Number
				|| Number(animal, "health") is not > 0
				|| !animal.TryGetProperty("bodyDistance", out var distance) || distance.ValueKind != JsonValueKind.Number)
			{
				continue;
			}

			var idText = id.GetString() ?? string.Empty;
			// A trader is an animal row too, and the blast's answer for it is a refusal path: the row kills
			// a creature, not the merchant the member may need.
			if (idText.StartsWith("trader", StringComparison.Ordinal))
			{
				continue;
			}

			var d = distance.GetDouble();
			if (d < SafeBodyDistance)
			{
				continue;
			}

			if (best is null || d < best.Value.Distance)
			{
				best = (idText, iid.GetInt32(), d);
			}
		}

		return best;
	}

	private static JsonElement Animals(JsonElement? scene)
	{
		Require(Boolean(scene, "ok"), "enemy bindings unavailable: " + Raw(scene));
		return scene!.Value.GetProperty("animals");
	}

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static double? Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
			? value.GetDouble()
			: null;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind is JsonValueKind.True or JsonValueKind.False
		&& value.GetBoolean();

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
