using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class CraftFramesCase : AcceptanceCase
{
	public override string Name => "craft-frames";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var host = context.Session.HostUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		await context.Session.CloseWindowAsync(host, token);
		context.Read("free two hands for the materials", await fixture.ReadAsync(host, "clear-carried", token, ("slots", "2")));
		var startup = await Act("read");
		var saved = Flag(startup, "savedOrStaged");
		context.Read("local recipe color preference", startup);
		Require(!Flag(startup, "duplicate"), "duplicate color setting on the game page");
		Require(Flag(startup, "fresh") && saved == Flag(startup, "applied"), "default or saved profile failed " + startup);
		try
		{
			await Act("on");
			await Act("open");
			await Act("category", 1);
			await Act("select", 3);
			var missing = await Row("missing foliage", false);
			Require(Flag(await Act("disable"), "disabledHeld"), "disabled recipe accepted a pointer click");
			await Act("supply", 0);
			await Act("supply", 1);
			var green = await Row("pickup while disabled", true);
			Require(!Flag(green, "nativeValue") && Flag(green, "applied"), "game options won over CUO colors");
			SameRow(missing, green);
			Require(!Flag(green, "rowEnabled"), "availability enabled a disabled control");
			await Act("enable");
			var hover = await Act("hover");
			Require(Flag(hover, "rowEnabled") && Text(hover, "rowTint") == Text(green, "rowTint"), "hover altered the base color");
			var selected = await Act("press");
			Require(Number(selected, "current") == 0, "the recipe button did not select rope");
			await Act("leave");
			await Act("withdraw", 1);
			var lost = await Row("selected after withdrawal", false);
			SameRow(green, lost);
			Require(Number(lost, "current") == 0 && Text(lost, "detail") != Text(selected, "detail"), "ingredient detail stale " + lost);
			await Act("withdraw", 0);
			var empty = await UntilAsync(() => Act("read"), s => Text(s, "detail") != Text(lost, "detail"), "last ingredient lost", token);
			SameRow(lost, empty);
			Require(!Flag(empty, "rowReady") && Correct(empty), "incomplete recipe changed color");
			await Act("supply", 0);
			var partial = await UntilAsync(() => Act("read"), s => Text(s, "detail") == Text(lost, "detail"), "one of two restored", token);
			context.Read("partial pickup with red frame", partial);
			SameRow(empty, partial);
			var denied = await Act("craft");
			context.Read("native refusal", denied);
			Require(Text(denied, "resultId") == "rope" && Number(denied, "inputCount") == 0
				&& Number(denied, "resultDelta") == 0, "missing recipe made a product " + denied);
			await Act("supply", 1);
			var restored = await Row("restored ingredients", true);
			await Act("off");
			var plain = await Row("white and gray", true);
			SameRow(restored, plain);
			Require(Flag(plain, "nativeValue") && !Flag(plain, "applied") && Text(plain, "rowTint") == "FFFFFF", "opt-out failed " + plain);
			await Act("on");
			await Row("contrast restored", true);
			await Act("category", 3);
			var other = await Act("read");
			Require(Number(other, "rows") > 0 && Number(other, "rowId") == 0 && Correct(other), "medicine list mismatch " + other);
			await Act("category", 1);
			var rebuilt = await Row("materials again", true);
			Require(Number(rebuilt, "rowId") != Number(plain, "rowId"), "stale row after category change");
			var made = await Act("craft");
			context.Read("native craft", made);
			Require(Number(made, "inputCount") == 2 && Number(made, "resultDelta") == 1 && Flag(made, "madeAfter"), "craft failed " + made);
			await Row("consumed both inputs", false);
			Require(!Flag(await Act("close"), "open"), "panel did not close");
			await Act("open");
			await Row("reopened", false);
		}
		finally
		{
			await Act("close");
			await Act(saved ? "off" : "on");
			var changed = await Act("reload");
			Require(saved != Flag(changed, "applied"), "game settings replaced the local preference");
			await Act(saved ? "on" : "off");
			var reloaded = await Act("reload");
			context.Read("reloaded saved choice", reloaded);
			Require(saved == Flag(reloaded, "applied") && saved == Flag(reloaded, "savedOrStaged"), "saved setting changed");
		}

		Task<JsonElement> Act(string mode, int index = 0) =>
			fixture.ReadAsync(host, Name, token, ("mode", mode), ("index", index.ToString(CultureInfo.InvariantCulture)));

		async Task<JsonElement> Row(string label, bool ready)
		{
			var row = await UntilAsync(() => Act("read"), s => Flag(s, "open") && Number(s, "rowId") != 0
				&& Flag(s, "rowReady") == ready && Correct(s), label, token);
			context.Read(label, row);
			return row;
		}
	}

	private static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
	private static bool Correct(JsonElement row) => Number(row, "pending") == 0 && Number(row, "mismatch") == 0;

	private static void SameRow(JsonElement before, JsonElement after)
	{
		Require(Number(before, "rowId") == Number(after, "rowId")
			&& Text(before, "rowSkill") == Text(after, "rowSkill")
			&& Text(before, "rowOutput") == Text(after, "rowOutput"), "list, skill or result was replaced " + after);
	}
}
