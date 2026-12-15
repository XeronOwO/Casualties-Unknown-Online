using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CraftingVesselCase : AcceptanceCase
{
	public override string Name => "crafting-vessel";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		context.Note(await context.Session.StartFreshRunAsync(token, "desolate"));
		context.UseMember(await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing member"));
		await context.WaitForCustodyAsync(token);
		var ids = "";
		var initial = await ReadAsync(false, "stage");
		context.Read("guest vessel matching", initial);
		ids = initial.GetProperty("ids").GetString()!;
		if (!initial.GetProperty("matched").GetBoolean())
		{
			throw new AssertionException("native ingredient match, highlight or pin disagrees " + initial);
		}
		await CheckPairAsync("before");
		var result = await ReadAsync(false, "make");
		context.Read("guest syringe", result);
		ids += "," + result.GetProperty("product").GetString();
		await CheckPairAsync("after");

		async Task<JsonElement> ReadAsync(bool host, string mode)
		{
			var args = new[] { ("mode", mode), ("ids", ids) };
			var state = host ? await context.RecipeAsync("craft-vessel", token, args) : await context.MemberRecipeAsync("craft-vessel", token, args);
			if (state is not { ValueKind: JsonValueKind.Object } row || !row.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
			{
				throw new AssertionException($"{mode} failed {state}");
			}
			return row;
		}

		async Task CheckPairAsync(string mode)
		{
			var watch = Stopwatch.StartNew();
			using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
			JsonElement[] pair;
			do
			{
				pair = await Task.WhenAll(ReadAsync(true, mode), ReadAsync(false, mode));
				if (pair.All(row => row.GetProperty("ready").GetBoolean()) && pair[1].GetProperty("local").GetBoolean())
				{
					context.Read("host " + mode, pair[0]);
					context.Read("guest " + mode, pair[1]);
					return;
				}
			} while (watch.Elapsed < TimeSpan.FromSeconds(12) && await timer.WaitForNextTickAsync(token));
			throw new AssertionException($"{mode} host {pair[0]} guest {pair[1]}");
		}
	}
}
