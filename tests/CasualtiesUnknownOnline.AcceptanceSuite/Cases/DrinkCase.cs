using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// Drive the game's DrinkLiquid on both bodies. Observe the sender's actual grid
/// change and the receiver's grid immediately after the reliable message arrives.
/// </summary>
internal sealed class DrinkCase : AcceptanceCase
{
	public override string Name => "world-drink";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var token = cancellationToken;
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token));
		await Task.WhenAll(DeclareAsync(context.Session.HostUrl), DeclareAsync(context.Session.MemberUrl));
		var x = 0;
		var y = 0;
		try
		{
			var anchor = await RunAsync(false, "begin", 0, token);
			x = anchor.GetProperty("x").GetInt32();
			y = anchor.GetProperty("y").GetInt32();
			await RunAsync(true, "begin", 0, token);
			foreach (var guest in new[] { false, true })
			{
				await CheckAsync(guest, 6, 6);
				await CheckAsync(guest, 0, 0);
				await CheckAsync(guest, 5, 5);
			}

			await CheckAsync(true, 5, 6);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await Task.WhenAll(RunAsync(false, "stop", 0, cleanup.Token), RunAsync(true, "stop", 0, cleanup.Token));
		}

		async Task DeclareAsync(string url)
		{
			var reply = await context.Session.ActionAsync(url, "declare", token, ("-Declare", Name));
			Require(Boolean(reply, "declared") == true, "missing drink probe " + reply);
		}

		async Task<JsonElement> RunAsync(bool guest, string mode, int liquid, CancellationToken ct)
		{
			var args = new (string, string)[] { ("mode", mode), ("liquid", liquid.ToString(CultureInfo.InvariantCulture)),
				("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)) };
			var result = guest ? await context.MemberRecipeAsync(Name, ct, args) : await context.RecipeAsync(Name, ct, args);
			Require(Boolean(result, "ok") == true, $"drink probe {mode} failed {result}");
			return result!.Value;
		}

		async Task CheckAsync(bool guest, int liquid, int remoteLiquid)
		{
			var label = $"{(guest ? "guest" : "host")} drink {liquid} peer {remoteLiquid}";
			var consumed = liquid == 5;
			await RunAsync(!guest, "stage", remoteLiquid, token);
			var own = await RunAsync(guest, "drink", liquid, token);
			context.Read(label, own);
			Require(Integer(own, "before") == liquid && Integer(own, "after") == (consumed ? 0 : liquid)
				&& Integer(own, "sent") == (consumed ? 1 : 0), $"{label} unexpected local result {own}");
			if (!consumed)
			{
				return;
			}

			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			var watch = Stopwatch.StartNew();
			JsonElement peer;
			do
			{
				peer = await RunAsync(!guest, "read", 0, token);
				if (Integer(peer, "received") > 0)
				{
					break;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(8) && await tick.WaitForNextTickAsync(token));
			context.Read(label + " received", peer);
			Require(Integer(peer, "received") == 1 && Integer(peer, "type") == liquid
				&& Integer(peer, "applied") == (liquid == remoteLiquid ? 0 : remoteLiquid), $"{label} unexpected receiver result {peer}");
		}
	}

	private static bool? Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.True
			: null;

	private static long Integer(JsonElement? reading, string property)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty(property, out var value))
		{
			return -1;
		}

		return value.ValueKind switch
		{
			JsonValueKind.Number => value.GetInt64(),
			JsonValueKind.String when long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
			_ => -1,
		};
	}

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
