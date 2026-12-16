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
		var cutterWear = 1f;
		var tubeSlot = -1;
		var torch = 1f;
		await VerifyAsync("before", false, false);
		torch = Number(await ReadAsync(true, "age", storage), "torch");
		var split = await ReadAsync(true, "split", storage);
		context.Read("host split products", split);
		cutterWear = Number(split, "tool");
		tubeSlot = split.GetProperty("slot").GetInt32();
		Require(cutterWear > 0f && cutterWear < 1f && tubeSlot >= 0, "missing cutter wear or loose product");
		storage += "," + Text(split, "ids");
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
			var guest = storage.Split(',').Length;
			var keys = ids.Split(',');
			Require(!keys.Contains("0") && keys.Distinct().Count() == keys.Length, "missing or duplicate ID in " + ids);
			var pair = await Task.WhenAll(ObserveAsync(true), ObserveAsync(false));
			context.Read("host " + step, pair[0]);
			context.Read("guest " + step, pair[1]);
			Task<JsonElement> ObserveAsync(bool host) => UntilAsync(() => ReadAsync(host, "read", ids), state =>
			{
				var rows = state.GetProperty("rows");
				return Held(0, "materialpouch") && Held(1, "scrapmetal", 0) && Held(2, "12gauge") && Held(3, "belt") && Held(4, "torch", 3)
					&& (made ? Spent(5) : Held(5, "scrapcube")) && Held(6, "makeshiftdiggingtool") && Near(6, cutterWear, 0.001f)
					&& (!made || (Held(7, "scraptube", 0) && Held(8, "scraptube") && Number(rows[8], "recordedSlot") == tubeSlot
						&& (!host || Number(rows[8], "slot") == tubeSlot)))
					&& Held(guest, "duffelbag") && Number(rows[guest], "swatch") == 3 && (host || Number(rows[guest], "colour") == 3)
					&& (made ? Spent(guest + 1) : Held(guest + 1, "stonefruitclosed", guest))
					&& Held(guest + 2, "wrench") && Near(guest + 2, wear, 0.001f) && Held(guest + 3, "canvas") && Held(guest + 4, "rope")
					&& (!made || (Near(4, torch, 0.04f) && Near(guest + 3, 0.85f, 0.02f) && Near(guest + 4, 0.75f, 0.02f) && Held(guest + 5, "stonefruitopen")));

				bool Spent(int index) => !rows[index].GetProperty("local").GetBoolean() && (Text(rows[index], "kind") == "Terminal"
					|| (restored && Text(rows[index], "kind") == "missing"));
				bool Near(int index, float level, float tolerance) => Math.Abs(Number(rows[index], "fill") - level) < tolerance
					&& (host != (index < guest) || Math.Abs(Number(rows[index], "amount") - level) < tolerance);
				bool Held(int index, string type, int parent = -1)
				{
					var row = rows[index];
					var local = host == (index < guest);
					var bag = parent < 0 ? "0" : keys[parent];
					return Text(row, "type") == type && Text(row, "kind") == (parent < 0 ? "Carried" : "Contained")
						&& (parent >= 0 || Text(row, "owner") == (index < guest ? hostId : context.MemberId)) && Text(row, "parent") == bag
						&& row.GetProperty("local").GetBoolean() == local && (!local || (Text(row, "actual") == type && Text(row, "bag") == bag));
				}
			}, (host ? "host " : "guest ") + step, token);
		}
	}
}
