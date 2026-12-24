using System.IO.Compression;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed record SavedEnemyRoster(string Survivor, string Killed, string Spawned)
{
	private const double DamageMarker = 41.25;
	private const double RuntimeMarker = 37.125;

	internal static async Task<SavedEnemyRoster> StageAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var stage = await context.RecipeAsync("enemy-save-stage", cancellationToken).ConfigureAwait(false);
		context.Read("enemy save fixture", stage);
		if (stage is not { ValueKind: JsonValueKind.Object } fixture
			|| !fixture.TryGetProperty("survivor", out var survivor) || !fixture.TryGetProperty("killed", out var killed))
		{
			throw new AssertionException("could not stage a damaged enemy, a genuine kill and a runtime spawn");
		}

		var survivorId = survivor.GetString()!;
		var killedId = killed.GetString()!;
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
		while (DateTime.UtcNow < deadline)
		{
			var reading = await context.RecipeAsync("enemy-table-read", cancellationToken).ConfigureAwait(false);
			var rows = Rows(reading, "enemies");
			var spawned = rows.Where(row => row.GetProperty("runtimeSpawned").GetBoolean() && HealthIs(row, RuntimeMarker)).ToArray();
			if (spawned.Length == 1 && rows.Any(row => IdOf(row) == survivorId && HealthIs(row, DamageMarker))
				&& rows.All(row => IdOf(row) != killedId))
			{
				var result = new SavedEnemyRoster(survivorId, killedId, IdOf(spawned[0]));
				context.Note("saved enemy IDs: " + result);
				return result;
			}

			await Task.Delay(250, cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the host's roster did not record the staged damage, spawn and removal");
	}

	internal async Task VerifyAsync(CaseContext context, string entry, CancellationToken cancellationToken)
	{
		await VerifyClientAsync(context, entry, member: false, cancellationToken).ConfigureAwait(false);
		await VerifyClientAsync(context, entry, member: true, cancellationToken).ConfigureAwait(false);
	}

	internal void VerifyCut(CaseContext context, string entry, string path)
	{
		using var snapshot = ZipFile.OpenRead(path);
		using var stream = snapshot.GetEntry("enemies.json")!.Open();
		using var table = JsonDocument.Parse(stream);
		JsonElement[] candidates = [.. table.RootElement.EnumerateArray()];
		var live = candidates.Where(row => row.GetProperty("kind").GetString() == "enemy")
			.ToDictionary(row => IdOf(row.GetProperty("enemy").GetProperty("entityId")));
		var removed = candidates.Where(row => row.GetProperty("kind").GetString() == "removed")
			.Select(row => IdOf(row.GetProperty("removed"))).ToHashSet();
		if (!live.TryGetValue(Survivor, out var survivor) || !HealthIs(survivor.GetProperty("enemy"), DamageMarker)
			|| !live.TryGetValue(Spawned, out var spawned) || !HealthIs(spawned.GetProperty("enemy"), RuntimeMarker)
			|| live.ContainsKey(Killed) || !removed.Contains(Killed))
		{
			throw new AssertionException(entry + " menu cut did not contain both marked enemies and the staged removal");
		}

		context.Note($"{entry} menu cut: {live.Count} live enemies and {removed.Count} removals, including the staged markers");
	}

	private async Task VerifyClientAsync(CaseContext context, string entry, bool member, CancellationToken cancellationToken)
	{
		var name = member ? "member" : "host";
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
		JsonElement? table = null;
		JsonElement? scene = null;
		while (DateTime.UtcNow < deadline)
		{
			table = member
				? await context.MemberRecipeAsync("enemy-table-read", cancellationToken).ConfigureAwait(false)
				: await context.RecipeAsync("enemy-table-read", cancellationToken).ConfigureAwait(false);
			var rows = Rows(table, "enemies");
			if (rows.Any(row => IdOf(row) == Survivor && HealthIs(row, DamageMarker))
				&& rows.Any(row => IdOf(row) == Spawned && row.GetProperty("runtimeSpawned").GetBoolean() && HealthIs(row, RuntimeMarker))
				&& rows.All(row => IdOf(row) != Killed))
			{
				scene = member
					? await context.MemberRecipeAsync("enemy-scene", cancellationToken).ConfigureAwait(false)
					: await context.RecipeAsync("enemy-scene", cancellationToken).ConfigureAwait(false);
				var animals = Rows(scene, "animals");
				if (animals.Count(row => HealthIs(row, DamageMarker)) == 1 && animals.Count(row => HealthIs(row, RuntimeMarker)) == 1)
				{
					context.Note($"{entry} {name}: {Survivor} at {DamageMarker}, {Spawned} at {RuntimeMarker}, killed {Killed} absent");
					return;
				}
			}

			await Task.Delay(250, cancellationToken).ConfigureAwait(false);
		}

		context.Read(entry + " " + name + " enemy table", table);
		context.Read(entry + " " + name + " enemy scene", scene);
		throw new AssertionException(entry + " " + name + " did not restore both marked bodies at their saved health and IDs");
	}

	private static JsonElement[] Rows(JsonElement? value, string field) =>
		value is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(field, out var rows) && rows.ValueKind == JsonValueKind.Array
			? [.. rows.EnumerateArray()]
			: [];

	private static bool HealthIs(JsonElement row, double expected) => Math.Abs(row.GetProperty("health").GetDouble() - expected) < 0.005;

	internal static string IdOf(JsonElement id) =>
		$"{id.GetProperty("epoch").GetUInt64():X}:{id.GetProperty("counter").GetUInt32()}:{id.GetProperty("generation").GetByte()}";
}
