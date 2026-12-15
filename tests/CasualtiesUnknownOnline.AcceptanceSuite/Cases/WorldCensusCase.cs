using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Compares native building populations by prefab ID on two clients in the same generated layer.</summary>
internal sealed class WorldCensusCase : AcceptanceCase
{
	public override string Name => "world-census";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
		var timeout = Stopwatch.StartNew();
		JsonElement?[] readings;
		Dictionary<string, int>? host;
		Dictionary<string, int>? member;
		do
		{
			readings = await Task.WhenAll(
				context.RecipeAsync("world-object-census", cancellationToken),
				context.MemberRecipeAsync("world-object-census", cancellationToken)).ConfigureAwait(false);
			host = ReadGroups(readings[0]);
			member = ReadGroups(readings[1]);
			if (host is { Count: > 0 } && member is not null && host.Count == member.Count
				&& host.All(group => member.TryGetValue(group.Key, out var count) && count == group.Value))
			{
				context.Read("census", readings[0]);
				context.Read("member glass", readings[1]?.GetProperty("glass"));
				context.Note($"both clients hold the same {host.Values.Sum()} building object(s)");
				return;
			}
		}
		while (timeout.Elapsed < TimeSpan.FromSeconds(10)
			&& await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		context.Read("host census", readings[0]);
		context.Read("member census", readings[1]);
		if (host is not { Count: > 0 } || member is not { Count: > 0 })
		{
			throw new AssertionException(
				$"both clients must return non-empty building groups (host: {host?.Count ?? 0}, member: {member?.Count ?? 0})");
		}

		var differences = host.Keys.Union(member.Keys, StringComparer.Ordinal)
			.OrderBy(id => id, StringComparer.Ordinal)
			.Select(id => (Id: id, Host: host.GetValueOrDefault(id), Member: member.GetValueOrDefault(id)))
			.Where(group => group.Host != group.Member)
			.ToList();
		var ids = string.Join('|', differences.Take(12).Select(group => group.Id));
		var positions = await Task.WhenAll(
			context.RecipeAsync("world-object-locations", cancellationToken, ("ids", ids)),
			context.MemberRecipeAsync("world-object-locations", cancellationToken, ("ids", ids))).ConfigureAwait(false);
		context.Read("host differing group locations", positions[0]);
		context.Read("member differing group locations", positions[1]);
		var summary = string.Join("; ", differences.Take(12).Select(group => $"{group.Id} {group.Host}/{group.Member}"));
		throw new AssertionException(
			$"native building counts differ in {differences.Count} group(s), host/member: {summary}");
	}

	private static Dictionary<string, int>? ReadGroups(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element
			|| !element.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True
			|| !element.TryGetProperty("groups", out var groups) || groups.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		var counts = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var group in groups.EnumerateArray())
		{
			if (group.ValueKind != JsonValueKind.Object || !group.TryGetProperty("id", out var id)
				|| id.ValueKind != JsonValueKind.String || !group.TryGetProperty("count", out var count)
				|| count.ValueKind != JsonValueKind.Number || !count.TryGetInt32(out var size) || size < 1)
			{
				return null;
			}

			var prefab = id.GetString()!;
			// The native glass-break effect can create a different number of shards on each client.
			if (prefab != "glassshards" && !counts.TryAdd(prefab, size))
			{
				return null;
			}
		}

		return counts;
	}
}
