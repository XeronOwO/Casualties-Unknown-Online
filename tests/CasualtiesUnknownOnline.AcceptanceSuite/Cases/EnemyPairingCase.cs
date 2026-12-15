using System.Diagnostics;
using System.Globalization;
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

		await CheckTargetingAsync(context, cancellationToken);
	}

	private static async Task CheckTargetingAsync(CaseContext context, CancellationToken token)
	{
		Task<JsonElement?> Body(string mode, string x, string y, string id, CancellationToken ct) =>
			context.MemberRecipeAsync("drill-pod-body", ct, ("mode", mode), ("x", x), ("y", y), ("bodyInstance", id));
		var original = await Body("read", "0", "0", "0", token);
		if (original is not { } body || !body.GetProperty("ok").GetBoolean() || !body.GetProperty("alive").GetBoolean()
			|| !body.GetProperty("simulated").GetBoolean())
		{
			throw new AssertionException("AI probe requires a live member body with physics enabled.");
		}

		var id = body.GetProperty("bodyInstance").GetRawText();
		var x = body.GetProperty("x");
		var y = body.GetProperty("y").GetRawText();
		var offset = (x.GetDouble() + 8).ToString(CultureInfo.InvariantCulture);
		try
		{
			var moved = await Body("place", offset, y, id, token);
			if (moved is not { } at || !at.GetProperty("ok").GetBoolean() || at.GetProperty("simulated").GetBoolean())
			{
				throw new AssertionException("Could not isolate the remote target from the host's colliders.");
			}

			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(180));
			var deadline = Stopwatch.StartNew();
			JsonElement? result;
			do
			{
				result = await context.RecipeAsync("enemy-target", token, ("x", offset), ("y", y));
				if (result is { } row && row.GetProperty("ok").GetBoolean())
				{
					context.Read("host native chase and retreat", row);
					if (row.GetProperty("initialTime").GetDouble() <= 0 || row.GetProperty("resetTime").GetDouble() != 3
						|| row.GetProperty("error").GetDouble() > 0.05 || row.GetProperty("retreat").GetDouble() < 9.99
						|| row.GetProperty("expiredRetreat").GetDouble() < 9.99
						|| row.GetProperty("distantMusic").GetDouble() != 0 || row.GetProperty("localMusic").GetDouble() != 5)
					{
						throw new AssertionException("The native movement decision missed the streamed member or lost retreat. " + row);
					}
					return;
				}
			}
			while (deadline.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(token));
			throw new AssertionException("Could not stage a guest-only target. " + result);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
			try
			{
				var back = await Body("place", x.GetRawText(), y, id, cleanup.Token);
				if (back is not { } position || !position.GetProperty("ok").GetBoolean())
				{
					throw new AssertionException("Could not restore the member position. " + back);
				}
			}
			finally
			{
				using var release = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await Body("unpin", "0", "0", id, release.Token);
			}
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
