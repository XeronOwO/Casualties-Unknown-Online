using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class ChipOperationCase : AcceptanceCase
{
	public override string Name => "chip-operation";
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await context.WaitForHostBodyAsync(token);
		await context.WaitForMemberBodyAsync(token);
		var fixture = new RemoteInventoryFixture(context);
		var host = context.Session.HostUrl;
		var guest = context.Session.MemberUrl;
		var registry = await fixture.ReadAsync(host, "console-registry", token);
		if (!Text(registry, "names").Split(',').Contains("brainsurgery_prepared"))
		{
			context.Note("Casualties Craft is absent from this edition");
			return;
		}

		Task<JsonElement> Run(string line) => fixture.ReadAsync(host, "console-run", token, ("line", line));
		Task<JsonElement> State(string side) => fixture.ReadAsync(side, "craft-surgery", token, ("mode", "read"));
		static bool Flag(JsonElement row, string key) => row.GetProperty(key).GetBoolean();
		string[] peers = [host, guest];
		foreach (var side in peers)
		{
			await fixture.ReadAsync(side, "clear-carried", token, ("slots", "2"));
		}
		var p = await State(host);
		var x = Number(p, "x");
		var y = Number(p, "y");
		await Run(FormattableString.Invariant($"/tp {context.MemberId} {x + 5} {y}"));
		await UntilAsync(() => State(guest), row => Math.Abs(Number(row, "x") - x) > 3, "guest beside host", token);
		await Run("/brainsurgery_prepared @a");
		foreach (var side in peers)
		{
			await UntilAsync(() => State(side), row => Number(row, "kit") > 0 && Number(row, "blood") > 0, "prepared kit", token);
		}

		await Exercise(guest, context.MemberId, complete: false);
		await Exercise(host, "host", complete: true);

		async Task Exercise(string owner, string patient, bool complete)
		{
			var observer = owner == host ? guest : host;
			Task<JsonElement> View(string side, string mode = "read") =>
				fixture.ReadAsync(side, "operation-view", token, ("mode", mode), ("patient", patient));
			bool Held(JsonElement r) => Flag(r, "found") && Flag(r, "occupied") && Flag(r, "blocked")
				&& !Flag(r, "paired") && !Flag(r, "arms") && !Flag(r, "torso") && Flag(r, "laid") && Number(r, "distance") < 0.1f;
			async Task Pair(string stage, bool onTable)
			{
				var pair = await Task.WhenAll(new[] { owner, observer }.Select(side => UntilAsync(() => View(side),
					row => onTable ? Held(row) && (side != owner || !Flag(row, "movement")) : Flag(row, "found") && !Flag(row, "occupied") && !Flag(row, "blocked") && (side != owner || Flag(row, "movement"))
						&& !Flag(row, "paired") && Flag(row, "arms") && Flag(row, "torso") && !Flag(row, "laid"),
					stage + (side == owner ? " patient" : " observer"), token)));
				context.Read(stage + " patient", pair[0]);
				context.Read(stage + " observer", pair[1]);
				Require(Flag(pair[0], "movement") != onTable, "wrong patient movement lock");
				if (onTable)
				{
					Require(Math.Abs(Number(pair[0], "headX") - Number(pair[1], "headX")) < 0.2f
						&& Math.Abs(Number(pair[0], "headY") - Number(pair[1], "headY")) < 0.2f, "head positions disagree");
				}
			}

			async Task Toggle(string bind, string field, bool expected)
			{
				await StagedKey.PressBindAsync(context, owner == host, bind, token);
				var view = await UntilAsync(() => View(owner), r => Held(r) && Flag(r, field) == expected, field + " " + expected, token);
				context.Read(bind + " " + expected, view);
			}

			var role = owner == host ? "host" : "guest";
			await UntilAsync(() => View(owner), r => Flag(r, "found") && Flag(r, "ready") && Number(r, "distance") < 4,
				"table ready at patient", token);
			if (owner == guest)
			{
				await UntilAsync(() => View(host), r => Flag(r, "found") && Text(r, "held") == "brainsurgerykit",
					"host received the held kit", token);
			}
			await View(owner, "begin");
			await Pair(role + " first visit", true);
			await View(owner, "cancel");
			await Pair(role + " interrupted", false);
			await View(owner, "begin");
			await Pair(role + " second visit", true);
			await View(owner, "mount");
			await View(observer, "mount");
			await Toggle("woundview", "medical", true);
			await Toggle("woundview", "medical", false);
			await Toggle("toggleinventory", "inventory", true);
			await Toggle("toggleinventory", "inventory", false);
			await Pair(role + " after input", true);
			if (complete)
			{
				var result = await UntilAsync(() => State(owner), r => Flag(r, "removed") && Flag(r, "alive") && Number(r, "chip") == 1,
					"personal chip removal", token, 90);
				context.Read("completed operation", result);
			}
			else
			{
				await View(owner, "cancel");
			}
			await Pair(role + " released", false);
		}
	}
}
