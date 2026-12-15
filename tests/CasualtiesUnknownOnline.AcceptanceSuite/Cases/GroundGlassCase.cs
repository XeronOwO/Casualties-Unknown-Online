using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class GroundGlassCase : AcceptanceCase
{
	public override string Name => "ground-glass";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var pair = await StageAsync(false);
		try
		{
			await StepAsync(true, "prosthetic", pair.First);
			await BothAsync(pair.Second, true);
			await StepAsync(false, "boots", pair.Second);
			var other = await StageAsync(true);
			await StepAsync(false, "bare", other.First);
			await BothAsync(other.Second, true);
			await StepAsync(true, "bare", other.Second);
		}
		finally
		{
			await ProbeAsync(true, "bare", "");
			await ProbeAsync(false, "bare", "");
		}

		async Task<(string First, string Second)> StageAsync(bool guest)
		{
			var staged = await ProbeAsync(guest, "stage", "");
			context.Read("glass stage", staged);
			var first = await IdentifyAsync("instance");
			var second = await IdentifyAsync("sibling");
			if (first == second || first[..first.LastIndexOf('/')] != second[..second.LastIndexOf('/')])
			{
				throw new AssertionException("the two shards need distinct tokens in one cell");
			}
			await BothAsync(first, true);
			await BothAsync(second, true);
			return (first, second);

			async Task<string> IdentifyAsync(string field)
			{
				var row = await WaitAsync(guest, "", r => Number(r, "found") == 1, staged.GetProperty(field).GetRawText());
				return row.GetProperty("key").GetString()!;
			}
		}

		async Task StepAsync(bool guest, string gear, string key)
		{
			var label = (guest ? "guest " : "host ") + gear;
			var before = await ProbeAsync(guest, gear, key);
			var observer = await ProbeAsync(!guest, "read", key);
			if (before.GetProperty("prosthetic").GetBoolean() != (gear == "prosthetic")
				|| (before.GetProperty("feet").GetString() == "tacticalboots") != (gear == "boots"))
			{
				throw new AssertionException(label + " gear did not settle " + before);
			}
			context.Read(label + " touch", await ProbeAsync(guest, "touch", key));
			// Limb.Update converts the prosthesis's ten skin points to half a muscle point.
			var local = await WaitAsync(guest, key, row => Number(row, "found") == 0
				&& (gear != "prosthetic" || Math.Abs(Number(before, "skin") - Number(row, "skin")) < 0.1f));
			context.Read(label + " local", local);
			var skin = Number(before, "skin") - Number(local, "skin");
			var muscle = Number(before, "muscle") - Number(local, "muscle");
			var pieces = Number(local, "pieces") - Number(before, "pieces");
			var condition = Number(before, "condition") - Number(local, "condition");
			var expected = gear switch
			{
				"boots" => condition > 0 && Math.Abs(condition - 0.1f * Number(before, "wearMultiplier")) < 0.0001f
					&& Math.Abs(skin) < 0.1f && Math.Abs(muscle) < 0.1f && pieces == 0,
				"prosthetic" => Math.Abs(skin) < 0.1f && Math.Abs(muscle - 0.5f) < 0.001f && pieces == 0,
				_ => skin is >= 24.9f and <= 40.1f && Math.Abs(muscle - 20f) < 0.1f && pieces == 5,
			};
			if (!expected)
			{
				throw new AssertionException($"{label} unexpected skin={skin}, muscle={muscle}, pieces={pieces}, wear={condition}");
			}
			var result = await BothAsync(key, false);
			context.Read(label + " host settled", result[0]);
			context.Read(label + " guest settled", result[1]);
			var peer = result[guest ? 0 : 1];
			if (Number(peer, "pieces") != Number(observer, "pieces") || Math.Abs(Number(peer, "skin") - Number(observer, "skin")) > 0.2f
				|| Math.Abs(Number(peer, "muscle") - Number(observer, "muscle")) > 0.2f)
			{
				throw new AssertionException(label + " injured the observer " + peer);
			}
		}

		Task<JsonElement[]> BothAsync(string key, bool present) => Task.WhenAll(
			WaitAsync(false, key, row => Number(row, "found") == (present ? 1 : 0) && row.GetProperty("recorded").GetBoolean() == present),
			WaitAsync(true, key, row => Number(row, "found") == (present ? 1 : 0)));

		async Task<JsonElement> WaitAsync(bool guest, string key, Func<JsonElement, bool> match, string instance = "0")
		{
			using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
			var clock = Stopwatch.StartNew();
			JsonElement row;
			do
			{
				row = await ProbeAsync(guest, "read", key, instance);
				if (match(row))
				{
					return row;
				}
			} while (clock.Elapsed < TimeSpan.FromSeconds(6) && await tick.WaitForNextTickAsync(token));
			throw new AssertionException((guest ? "guest" : "host") + " glass did not settle " + row);
		}

		async Task<JsonElement> ProbeAsync(bool guest, string mode, string key, string instance = "0")
		{
			var args = new[] { ("mode", mode), ("key", key), ("instance", instance) };
			var result = guest ? await context.MemberRecipeAsync(Name, token, args) : await context.RecipeAsync(Name, token, args);
			return result is { } value && value.GetProperty("ok").GetBoolean() ? value : throw new AssertionException(mode + " failed " + result);
		}
	}

	private static float Number(JsonElement row, string key) => row.GetProperty(key).GetSingle();
}
