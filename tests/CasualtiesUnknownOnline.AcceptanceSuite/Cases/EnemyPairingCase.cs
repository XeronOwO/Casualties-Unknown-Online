using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Both clients hold one native animal per host identity and agree on its prefab and position.</summary>
internal sealed class EnemyPairingCase : AcceptanceCase
{
	private const double Reach = 3d;

	public override string Name => "enemy-pairing";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		var deadline = Stopwatch.StartNew();
		JsonElement?[] readings;
		string? mismatch;
		do
		{
			readings = await Task.WhenAll(
				context.RecipeAsync("enemy-scene-identities", cancellationToken),
				context.MemberRecipeAsync("enemy-scene-identities", cancellationToken)).ConfigureAwait(false);
			mismatch = Compare(readings[0], readings[1]);
			if (mismatch is null)
			{
				break;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(8)
			&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		context.Read("host native enemy identities", readings[0]);
		context.Read("member native enemy identities", readings[1]);
		if (mismatch is not null)
		{
			throw new AssertionException(mismatch);
		}
	}

	private static string? Compare(JsonElement? host, JsonElement? member)
	{
		var hostAnimals = ReadAnimals(host);
		var memberAnimals = ReadAnimals(member);
		if (hostAnimals is not { Count: > 0 } || memberAnimals is null)
		{
			return "Both native scenes must have valid, unique bindings and the host must have enemies.";
		}

		if (hostAnimals.Count != memberAnimals.Count)
		{
			return $"Native enemy counts differ, host {hostAnimals.Count}, member {memberAnimals.Count}.";
		}

		foreach (var (id, animal) in hostAnimals)
		{
			if (!memberAnimals.TryGetValue(id, out var copy) || animal.Prefab != copy.Prefab)
			{
				return $"The member scene did not bind {id} to prefab {animal.Prefab}.";
			}

			var dx = animal.X - copy.X;
			var dy = animal.Y - copy.Y;
			if (dx * dx + dy * dy > Reach * Reach)
			{
				return $"Enemy {id} ({animal.Prefab}) was {Math.Sqrt(dx * dx + dy * dy):0.##} units apart.";
			}
		}

		return null;
	}

	private static Dictionary<string, Animal>? ReadAnimals(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } row || !row.TryGetProperty("animals", out var animals)
			|| animals.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		var result = new Dictionary<string, Animal>(StringComparer.Ordinal);
		foreach (var animal in animals.EnumerateArray())
		{
			var id = animal.GetProperty("id").GetString();
			var prefab = animal.GetProperty("prefab").GetString();
			if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(prefab)
				|| !result.TryAdd(id, new Animal(prefab, animal.GetProperty("x").GetDouble(), animal.GetProperty("y").GetDouble())))
			{
				return null;
			}
		}

		return result;
	}

	private sealed record Animal(string Prefab, double X, double Y);
}
