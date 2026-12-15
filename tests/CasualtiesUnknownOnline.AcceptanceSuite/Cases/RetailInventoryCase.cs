using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class RetailInventoryCase : AcceptanceCase
{
	public override string Name => "retail-inventory";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		context.Note(await context.Session.StartFreshRunAsync(token, "desolate"));
		context.UseMember(await MemberAsync());
		await context.WaitForCustodyAsync(token);
		var hostId = Text(await context.Session.ActionAsync(context.Session.HostUrl, "state", token), "steamId");
		var stage = await Task.WhenAll(ReadAsync(true, "store"), ReadAsync(false, "stage"));
		context.Read("host storage", stage[0]);
		context.Read("guest native recipe", stage[1]);
		var tools = Text(stage[1], "ids");
		var storage = Text(stage[0], "ids");
		var wear = 1f;
		var torch = 1f;
		await VerifyAsync("before", false, false);
		torch = Number(await ReadAsync(true, "age", storage), "torch");
		var made = await ReadAsync(false, "make", tools);
		context.Read("guest opened fruit", made);
		wear = Number(made, "tool");
		Require(wear > 0f && wear < 1f, "native tool wear missing");
		tools += "," + Text(made, "product");
		await VerifyAsync("after", true, false);
		await new CharacterContinueCase().RunAsync(context, token);
		context.UseMember(await MemberAsync());
		await context.WaitForCustodyAsync(token);
		await VerifyAsync("restored", true, true);
		Require(new[] { "preview", "condensed", "example", "chinese" }.All(key => stage[1].GetProperty(key).GetBoolean()),
			"native recipe preview, pin or example mismatch " + stage[1]);

		async Task<string> MemberAsync() => await context.Session.SingleMemberIdAsync(token) ?? throw new AssertionException("missing guest");

		async Task<JsonElement> ReadAsync(bool host, string mode, string ids = "")
		{
			var args = new[] { ("mode", mode), ("ids", ids) };
			var result = host ? await context.RecipeAsync(Name, token, args) : await context.MemberRecipeAsync(Name, token, args);
			if (result is not { ValueKind: JsonValueKind.Object } row || !row.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
			{
				throw new AssertionException($"{mode} failed {result}");
			}
			return row;
		}

		async Task VerifyAsync(string step, bool made, bool restored)
		{
			var ids = storage + "," + tools;
			var keys = ids.Split(',');
			Require(!keys.Contains("0") && keys.Distinct().Count() == keys.Length, "missing or duplicate ID in " + ids);
			var pair = await Task.WhenAll(ObserveAsync(true), ObserveAsync(false));
			context.Read("host " + step, pair[0]);
			context.Read("guest " + step, pair[1]);
			Task<JsonElement> ObserveAsync(bool host) => UntilAsync(() => ReadAsync(host, "read", ids), state =>
			{
				var rows = state.GetProperty("rows");
				return Held(0, "materialpouch") && Held(1, "scrapmetal", 0) && Held(2, "12gauge") && Held(3, "belt") && Held(4, "torch", 3)
					&& Held(5, "duffelbag") && Number(rows[5], "swatch") == 3 && (host || Number(rows[5], "colour") == 3)
					&& (made ? !rows[6].GetProperty("local").GetBoolean() && (Text(rows[6], "kind") == "Terminal" || (restored && Text(rows[6], "kind") == "missing"))
						: Held(6, "stonefruitclosed", 5))
					&& Held(7, "wrench") && Near(7, wear, 0.001f) && Held(8, "canvas") && Held(9, "rope")
					&& (!made || (Near(4, torch, 0.04f) && Near(8, 0.85f, 0.02f) && Near(9, 0.75f, 0.02f) && Held(10, "stonefruitopen")));

				bool Near(int index, float level, float tolerance) => Math.Abs(Number(rows[index], "fill") - level) < tolerance
					&& (host != (index < 5) || Math.Abs(Number(rows[index], "amount") - level) < tolerance);
				bool Held(int index, string type, int parent = -1)
				{
					var row = rows[index];
					var local = host == (index < 5);
					var bag = parent < 0 ? "0" : keys[parent];
					return Text(row, "type") == type && Text(row, "kind") == (parent < 0 ? "Carried" : "Contained")
						&& (parent >= 0 || Text(row, "owner") == (index < 5 ? hostId : context.MemberId)) && Text(row, "parent") == bag
						&& row.GetProperty("local").GetBoolean() == local && (!local || (Text(row, "actual") == type && Text(row, "bag") == bag));
				}
			}, (host ? "host " : "guest ") + step, token);
		}
	}
}
