using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

internal sealed class WorldCommandsCase : AcceptanceCase
{
	public override string Name => "world-commands";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		var fixture = new RemoteInventoryFixture(context);
		await context.WaitForCustodyAsync(token);
		context.Note(await run.BringTheMemberBesideTheHostAsync(Name, token));
		await Task.WhenAll(run.CloseWindowAsync(host, token), run.CloseWindowAsync(guest, token));
		var x = 0;
		var y = 0;
		var area = await Sample(guest, "stage", token);
		x = Int(area, "x");
		y = Int(area, "y");
		context.Read("native bindings and empty destination", area);
		Require(!Flag(area, "f3"), "F3 was already a game binding");
		var enable = !Flag(await fixture.ReadAsync(host, "host-rules-read", token), "allowMemberCheatVerbs");
		var grant = !Flag(await fixture.ReadAsync(guest, "console-registry", token), "canGive");
		var first = $"{x} {y}";
		var second = $"{x + 2} {y + 1}";
		var start = context.MemberId;
		var categoryItems = new HashSet<string>();
		try
		{
			await Sample(host, "install", token);
			await Sample(guest, "install", token);
			await DebugKeys();
			var unknown = await Command(host, $"/setblock {first} cu:glass", token);
			Require(Text(unknown, "key") == "edit.tile" && All(await Sample(host, "read", token), "front", 0),
				"an unregistered namespace selected a built-in tile");
			if (grant)
			{
				var rejected = await Command(guest, $"/setblock {first} casualties_unknown:glass", token);
				Require(!Flag(rejected, "accepted") && All(await Sample(host, "read", token), "front", 0),
					"a member without a grant could edit");
			}

			if (enable)
			{
				await Command(host, "/gamerule allowMemberCheatVerbs true", token);
				await UntilAsync(() => fixture.ReadAsync(guest, "host-rules-read", token),
					s => Flag(s, "allowMemberCheatVerbs"), "member rule", token);
			}

			if (grant)
			{
				await Command(host, "/op " + start, token);
				await UntilAsync(() => fixture.ReadAsync(guest, "console-registry", token),
					s => Flag(s, "canGive"), "member permission", token);
			}

			var who = await fixture.ReadAsync(guest, "console-registry", token);
			var speaker = Text(who, "speaker");
			var before = await Native("read");
			var hostBefore = await fixture.ReadAsync(host, "native-console-route", token, ("line", "read"));
			await Native("addxp str 1");
			var result = await UntilAsync(() => Native("read"),
				s => Text(s, "lastKey") == "native.sent" && Number(s, "strengthXp") > Number(before, "strengthXp"), "guest owner XP", token);
			var hostAfter = await fixture.ReadAsync(host, "native-console-route", token, ("line", "read"));
			context.Read("native member XP before", before);
			context.Read("native member XP and attributed result", result);
			Require(!Flag(result, "active") && !Flag(result, "opened")
				&& Int(result, "historyCount") == Int(before, "historyCount") + 1
				&& Number(hostBefore, "strengthXp") == Number(hostAfter, "strengthXp")
				&& speaker.Length > 1 && Text(result, "lastLine").StartsWith(speaker, StringComparison.Ordinal),
				"native XP changed the wrong player, input focus, history or issuer");
			await Command(guest, "/coagulate", token);
			context.Read("member slash coagulate", await UntilAsync(() => Native("read"),
				s => Text(s, "lastKey") == "native.sent" && Text(s, "lastLine").Contains("/coagulate", StringComparison.Ordinal)
					&& Text(s, "lastLine").StartsWith(speaker, StringComparison.Ordinal), "member owner reply", token));

			await Toggle(guest, true);
			await Tab("first", first, "/fillbg " + first);
			await Tab("second", second, $"/fillbg {first} {second}");
			await Tab("block", "casualties_unknown:glass", $"/fillbg {first} {second} casualties_unknown:glass");
			await Sample(guest, "submit", token);
			await Compare("guest background", 0, 7);
			await Toggle(guest, false);
			await Command(guest, $"/setblockbg {first} casualties_unknown:air", token);
			await UntilAsync(() => Sample(host, "read", token), s => IntAt(s, "back", 0) == 0, "background correction", token);
			await Command(host, $"/clonebg {second} {second} {first} masked", token);
			await Compare("single background clone", 0, 7);
			await Command(host, $"/fill {second} {first} casualties_unknown:wood keep", token);
			await Compare("reverse foreground", 11, 7);
			await Command(host, $"/setblock {first} casualties_unknown:air", token);
			await UntilAsync(() => Sample(guest, "read", token), s => IntAt(s, "front", 0) == 0, "foreground correction", token);
			await Command(guest, $"/clone {second} {second} {first}", token);
			await Compare("member clone", 11, 7);
			var outside = await Command(host, $"/fill {first} 999999 0 casualties_unknown:air", token);
			Require(Text(outside, "key") == "edit.bounds", "off-map edit accepted");
			await Command(guest, "/noclip on", token);
			await Sample(guest, "aim", token);
			var pointer = await UntilAsync(() => Sample(guest, "read", token),
				s => Near(s, "cx", x + 0.25f) && Near(s, "cy", y + 0.75f), "member world point", token);
			await Command(guest, "/teleport cursor", token);
			context.Read("member arrived at own pointer", await UntilAsync(() => Sample(guest, "read", token),
				s => Near(s, "px", Number(pointer, "cx")) && Near(s, "py", Number(pointer, "cy")), "member pointer", token));
			var px = Number(pointer, "px");
			var py = Number(pointer, "py");
			await Command(guest, FormattableString.Invariant($"/tp @s {px:F9} {py:F9}"), token);
			await UntilAsync(() => Sample(guest, "read", token),
				s => Near(s, "px", px) && Near(s, "py", py), "return to original point", token);
			await Command(guest, "/noclip off", token);
			await Category();
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			try
			{
				await Task.WhenAll(Sample(host, "stop", cleanup.Token), Sample(guest, "stop", cleanup.Token));
			}
			finally
			{
				if (grant && Flag(await fixture.ReadAsync(guest, "console-registry", cleanup.Token), "canGive"))
				{
					await Command(host, "/deop " + start, cleanup.Token);
				}

				if (enable && Flag(await fixture.ReadAsync(host, "host-rules-read", cleanup.Token), "allowMemberCheatVerbs"))
				{
					await Command(host, "/gamerule allowMemberCheatVerbs false", cleanup.Token);
				}
			}
		}

		await context.RejoinMemberAsync(token);
		Require(context.MemberId == start, "rejoin changed identity");
		await Compare("rejoin", 11, 7);
		await FloatingItems("rejoin");
		var cut = await SaveContinueCycle.LeaveWorldAsync(context, token);
		CheckSave(context, cut, Int(area, "col"), Int(area, "row"));
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, start, token);
		await SaveContinueCycle.ContinueOnlyAsync(context, token);
		context.Note(await run.WaitForMemberToFollowContinueAsync(start, token));
		await Compare("restored", 11, 7);
		await FloatingItems("restored");

		Task<JsonElement> Sample(string url, string mode, CancellationToken ct) =>
			fixture.ReadAsync(url, "world-commands", ct, ("mode", mode),
				("x", x.ToString(CultureInfo.InvariantCulture)), ("y", y.ToString(CultureInfo.InvariantCulture)));

		Task<JsonElement> Native(string line) => fixture.ReadAsync(guest, "native-console-route", token, ("line", line));

		async Task<JsonElement> Command(string url, string line, CancellationToken ct)
		{
			var answer = await fixture.ReadAsync(url, "console-run", ct, ("line", line));
			context.Read((url == host ? "host " : "guest ") + line, answer);
			Require(Text(answer, "error").Length == 0, "command exception " + answer);
			return answer;
		}

		async Task Category()
		{
			var before = await Sample(host, "pool", token);
			var category = Text(before, "category");
			var count = Int(before, "expected");
			var existing = before.GetProperty("rows").EnumerateArray().Select(row => Text(row, "id")).ToHashSet();
			IEnumerable<JsonElement> Added(JsonElement state) =>
				state.GetProperty("rows").EnumerateArray().Where(row => !existing.Contains(Text(row, "id")));
			await Command(guest, "/spawncategory " + category + " player", token);
			var placed = await UntilAsync(() => Sample(host, "pool", token), s => Added(s).Count() == count, "host category items", token);
			categoryItems.UnionWith(Added(placed).Select(row => Text(row, "id")));
			context.Read("scattered category on host", placed);
			Require(categoryItems.Count == count && Added(placed).All(row => Number(row, "gravity") == 0)
				&& Added(placed).Select(row => (Number(row, "px"), Number(row, "py"))).Distinct().Count() > 1,
				"category items did not have distinct identities, scattered positions and zero gravity");
			await FloatingItems("spawn");
		}

		async Task FloatingItems(string stage)
		{
			bool Match(JsonElement state)
			{
				var rows = state.GetProperty("rows").EnumerateArray().Where(row => categoryItems.Contains(Text(row, "id"))).ToArray();
				return rows.Length == categoryItems.Count && categoryItems.SetEquals(rows.Select(row => Text(row, "id")))
					&& rows.All(row => Number(row, "gravity") == 0);
			}

			foreach (var url in new[] { host, guest })
			{
				var label = stage + (url == host ? " host" : " member") + " floating items";
				context.Read(label, await UntilAsync(() => Sample(url, "pool", token), Match, label, token));
			}
		}

		async Task Compare(string label, int foreground, int background)
		{
			var pair = await Task.WhenAll(new[] { host, guest }.Select(url => UntilAsync(
				() => Sample(url, "read", token), s => All(s, "front", foreground) && All(s, "back", background), label, token)));
			context.Read(label + " host", pair[0]);
			context.Read(label + " guest", pair[1]);
		}

		async Task Tab(string mode, string firstCandidate, string expected)
		{
			var stage = await Sample(guest, mode, token);
			var ready = await UntilAsync(() => Sample(guest, "read", token),
				s => Int(s, "frame") > Int(stage, "frame") && Text(s, "first") == firstCandidate, mode + " candidate", token);
			Require(Flag(ready, "ready") && Flag(ready, "visible"), "readout disappeared while typing");
			context.Read(mode + " candidate", ready);
			var tab = await fixture.ReadAsync(guest, "console-completion-input", token, ("action", "tab"));
			Require(Flag(tab, "consumed") && Text(tab, "input") == expected, "Tab did not commit " + expected + " " + tab);
		}

		async Task Press(string url)
		{
			await Sample(url, "down", token);
			await UntilAsync(() => Sample(url, "read", token), s => Flag(s, "held"), "F3 press", token);
		}

		async Task<JsonElement> Toggle(string url, bool visible)
		{
			await Press(url);
			await Sample(url, "release", token);
			return await UntilAsync(() => Sample(url, "read", token),
				s => Flag(s, "visible") == visible && (!visible || Flag(s, "ready")), "readout", token);
		}

		async Task DebugKeys()
		{
			await Command(host, "/noclip on", token);
			var shown = await Toggle(host, true);
			context.Read("readout visible", shown);
			await Press(host);
			await Sample(host, "copy", token);
			var copied = await UntilAsync(() => Sample(host, "read", token), s => Text(s, "copied").StartsWith("/tp "), "copy", token);
			await Sample(host, "release", token);
			var stable = await UntilAsync(() => Sample(host, "read", token), s => !Flag(s, "held"), "chord released", token);
			Require(Flag(stable, "visible") && Flag(stable, "craft") == Flag(shown, "craft"), "copy toggled a surface");
			await Command(host, "/tp ~1 ~", token);
			await UntilAsync(() => Sample(host, "read", token), s => Near(s, "px", Number(copied, "px") + 1), "move before paste", token);
			await Command(host, Text(copied, "copied"), token);
			context.Read("paste returned to the same point", await UntilAsync(() => Sample(host, "read", token),
				s => Number(s, "px") == Number(copied, "px") && Number(s, "py") == Number(copied, "py"), "exact paste", token));
			await Toggle(host, false);
			if (Text(shown, "craftKey") == "C")
			{
				foreach (var open in new[] { !Flag(shown, "craft"), Flag(shown, "craft") })
				{
					await Sample(host, "copy", token);
					var result = await UntilAsync(() => Sample(host, "read", token),
						s => Flag(s, "craft") == open, "standalone C", token);
					context.Read("C follows native crafting binding", result);
					await Sample(host, "release", token);
				}
			}

			await Command(host, "/noclip off", token);
		}
	}

	private static int Int(JsonElement row, string name) => row.GetProperty(name).GetInt32();
	private static bool Flag(JsonElement row, string name) => row.GetProperty(name).GetBoolean();
	private static int IntAt(JsonElement row, string name, int index) => row.GetProperty(name)[index].GetInt32();
	private static bool All(JsonElement row, string name, int tile) =>
		row.GetProperty(name).EnumerateArray().All(cell => cell.GetInt32() == tile);
	private static bool Near(JsonElement row, string name, float expected) => Math.Abs(Number(row, name) - expected) < 0.02f;

	private static void CheckSave(CaseContext context, string cut, int x, int y)
	{
		var start = cut.LastIndexOf("backup ", StringComparison.Ordinal);
		Require(start >= 0, "no save backup");
		start += "backup ".Length;
		var end = cut.IndexOf(';', start);
		Require(end > start, "no save path");
		using var archive = ZipFile.OpenRead(context.ResolveHostSavePath(cut[start..end]));
		using var stream = archive.GetEntry("world-blocks.json")!.Open();
		using var doc = JsonDocument.Parse(stream);
		var cells = doc.RootElement.EnumerateArray().Where(row => row.GetProperty("kind").GetString() == "block-state")
			.Select(row => row.GetProperty("blockState"))
			.Where(cell => Int(cell, "x") == x && Int(cell, "y") == y).ToArray();
		Require(cells.Length == 2 && cells.Any(cell => Int(cell, "block") == 11 && (!cell.TryGetProperty("background", out var plane) || !plane.GetBoolean()))
			&& cells.Any(cell => Int(cell, "block") == 7 && Flag(cell, "background")), "missing plane in the menu cut");
		context.Note("world-blocks.json captured wood and background glass at the same cell");
	}
}
