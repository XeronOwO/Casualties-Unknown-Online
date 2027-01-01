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
		var releasedId = "";
		var floor = 0;
		var center = x + 1 + (x + 1.5f < Number(area, "px") ? -5 : 5);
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

			await VerifyHeal(guest, host, "/heal", 1);
			await VerifyHeal(host, guest, "/heal @a", 2);
			await FlightAsync();
			var who = await fixture.ReadAsync(guest, "console-registry", token);
			var speaker = Text(who, "speaker");
			var before = await Native("read");
			Require(!Flag(before, "opened") && !Flag(before, "active"), "XP check requires both editors closed at the start");
			var hostBefore = await fixture.ReadAsync(host, "native-console-route", token, ("line", "read"));
			await Native("addxp str 1");
			var result = await UntilAsync(() => Native("read"),
				s => Text(s, "lastKey") == "native.applied" && Number(s, "strengthXp") > Number(before, "strengthXp"), "guest owner XP", token);
			var hostAfter = await fixture.ReadAsync(host, "native-console-route", token, ("line", "read"));
			context.Read("native member XP before", before);
			context.Read("native member XP and direct result", result);
			Require(!Flag(result, "active") && !Flag(result, "opened")
				&& Int(result, "historyCount") == Int(before, "historyCount") + 1
				&& Number(hostBefore, "strengthXp") == Number(hostAfter, "strengthXp")
				&& speaker.Length > 1 && !Text(result, "lastLine").StartsWith(speaker, StringComparison.Ordinal),
				"native XP changed the wrong player, input focus, history or issuer");
			await Command(guest, "/coagulate", token);
			context.Read("member slash coagulate", await UntilAsync(() => Native("read"),
				s => Text(s, "lastKey") == "native.applied" && Text(s, "lastLine").Contains("/coagulate", StringComparison.Ordinal)
					&& !Text(s, "lastLine").StartsWith(speaker, StringComparison.Ordinal), "member owner reply", token));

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
		await SettledItems("rejoin");
		var cut = await SaveContinueCycle.LeaveWorldAsync(context, token);
		CheckSave(context, cut, Int(area, "col"), Int(area, "row"));
		await SaveContinueCycle.WaitForSubscribedMemberAtMenuAsync(context, start, token);
		await SaveContinueCycle.ContinueOnlyAsync(context, token);
		context.Note(await run.WaitForMemberToFollowContinueAsync(start, token));
		await Compare("restored", 11, 7);
		await SettledItems("restored");
		await ThrowRestoredItem(releasedId);
		await DrillGravity("native", 0f);
		await DrillGravity("online", 1f);

		async Task FlightAsync()
		{
			Task<JsonElement> Read(string url, string mode = "read") =>
				fixture.ReadAsync(url, "noclip-flight", token, ("mode", mode));

			await Command(host, "/noclip @a on", token);
			try
			{
				foreach (var url in new[] { host, guest })
				{
					var role = url == host ? "host" : "member";
					await UntilAsync(() => Read(url), state => Flag(state, "flying") && Flag(state, "remote")
						&& Flag(state, "standing"), role + " pair in flight", token);
					var hazards = await Read(url, "hazards");
					var plant = await Read(url, "plant");
					var targets = await Read(url, "targets");
					context.Read(role + " flight targets", targets);
					Require(targets.GetProperty("crystal").ValueKind == JsonValueKind.False
						&& targets.GetProperty("drone").ValueKind == JsonValueKind.False, role + " targeted in flight");
					context.Read(role + " flight hazards", hazards);
					context.Read(role + " flight grab", plant);
					Require(new[] { "heart", "turret", "cannon", "hit" }.All(key => hazards.GetProperty(key).ValueKind == JsonValueKind.False)
						&& plant.GetProperty("snag").ValueKind == JsonValueKind.False, role + " triggered a hazard");

					for (var pass = 0; pass < 2; pass++)
					{
						var collapse = await Read(url, "collapse");
						Require(!Flag(collapse, "standing") && !Flag(collapse, "limbs"), role + " falling ragdoll");
						var impulse = await Read(url, "impact");
						var stable = await UntilAsync(() => Read(url), state => Int(state, "frame") > Int(impulse, "frame") + 3,
							role + " after impulse", token);
						context.Read(role + " suspended " + pass, stable);
						Require(!Flag(stable, "simulated") && !Flag(stable, "limbs") && Flag(stable, "protectedEars")
							&& Near(stable, "height", Number(collapse, "anchor"))
							&& Near(stable, "torso", Number(collapse, "torso"))
							&& Near(stable, "velocity", 0) && Near(stable, "last", 0) && Near(stable, "wind", 0),
							role + " retained fall motion: " + stable);
						await Command(host, "/heal @a", token);
						await UntilAsync(() => Read(url), state => Flag(state, "standing") && Flag(state, "conscious"),
							role + " recovery", token);
					}
				}
			}
			finally
			{
				using var reset = new CancellationTokenSource(TimeSpan.FromSeconds(8));
				await Command(host, "/noclip @a off", reset.Token);
			}

			foreach (var url in new[] { host, guest })
			{
				await UntilAsync(() => Read(url), s => !Flag(s, "flying") && !Flag(s, "remote") && Flag(s, "simulated"),
					"normal physics and targeting", token);
				var targets = await Read(url, "targets");
				context.Read((url == host ? "host" : "member") + " normal targets", targets);
				Require(Flag(targets, "crystal") && Flag(targets, "drone"), "missing targets after landing");
			}
		}

		async Task DrillGravity(string route, float expected)
		{
			var check = await fixture.ReadAsync(host, "drill-gravity", token, ("route", route));
			context.Read(route + " drill release", check);
			Require(Flag(check, "consoleBefore") == Flag(check, "consoleAfter") && Flag(check, "selectionRestored"),
				route + " drill control changed console focus " + check);
			var rows = Rows(check).ToArray();
			Require(rows.Length == 2 && rows.Count(row => Flag(row, "thrown")) == 1
				&& rows.All(row => Flag(row, "held") && Flag(row, "released")
					&& Number(row, "initial") == expected && Number(row, "inHand") == expected
					&& Number(row, "after") == expected && (!Flag(row, "thrown") || Number(row, "speed") > 0)),
				route + " drill pickup, drop or throw did not preserve the creation physics " + check);
		}

		async Task VerifyHeal(string issuer, string observer, string command, int targetCount)
		{
			Task<JsonElement> Read(string url) => fixture.ReadAsync(url, "console-registry", token);
			var initial = await Read(issuer);
			var received = await Read(observer);
			Require(Flag(await Command(issuer, command, token), "accepted"), command + " was refused");
			var own = await UntilAsync(() => Read(issuer), row => Int(row, "heals") >= Int(initial, "heals") + targetCount, "issuer confirmation", token);
			var seen = await UntilAsync(() => Read(observer), row => Int(row, "heals") >= Int(received, "heals") + targetCount, "observer confirmation", token);
			context.Read(command + " issuer", own);
			context.Read(command + " observer", seen);
			var actor = Text(own, "actor");
			Require(Int(own, "heals") == Int(initial, "heals") + targetCount && Int(seen, "heals") == Int(received, "heals") + targetCount
				&& Text(own, "healKind") == "Success" && Text(seen, "healKind") == "Observed" && actor.Length > 0
				&& !Text(own, "healText").StartsWith(Text(own, "speaker"), StringComparison.Ordinal)
				&& Text(seen, "healText").StartsWith(actor, StringComparison.Ordinal)
				&& (Text(own, "language") != Text(seen, "language") || Text(seen, "healText").EndsWith(Text(own, "healText"), StringComparison.Ordinal)),
				"missing, duplicate or incorrectly attributed result for " + command);
		}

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

		Task<JsonElement> Pool(string url, string mode = "read", string id = "0") =>
			fixture.ReadAsync(url, "category-items", token, ("mode", mode), ("id", id));

		static IEnumerable<JsonElement> Rows(JsonElement state) => state.GetProperty("rows").EnumerateArray();

		async Task Category()
		{
			// The pointer target only guarantees six empty tiles. A block edit cannot
			// clear an existing prop or loose body from the drop and throw paths.
			Task<JsonElement> Chamber(string url, string mode, int bottom) =>
				fixture.ReadAsync(url, "world-commands", token, ("mode", mode),
					("x", center.ToString(CultureInfo.InvariantCulture)), ("y", bottom.ToString(CultureInfo.InvariantCulture)));
			var site = await Chamber(host, "landing", y + 2);
			context.Read("host landing area", site);
			floor = Int(site, "floor");
			var dropY = floor + 4.5f;
			var before = await Pool(host);
			var category = Text(before, "category");
			var count = Int(before, "expected");
			var existing = Rows(before).Select(row => Text(row, "id")).ToHashSet();
			IEnumerable<JsonElement> Added(JsonElement state) =>
				Rows(state).Where(row => !existing.Contains(Text(row, "id")));
			// A rolling control can leave an open platform. Give each control its
			// own release point and keep the landing area clear of nearby terrain.
			await Command(host, $"/fill {center - 6} {floor} {center + 6} {floor + 8} casualties_unknown:air", token);
			await Command(host, $"/fill {center - 7} {floor - 1} {center + 7} {floor - 1} casualties_unknown:wood keep", token);
			foreach (var wall in new[] { center - 7, center + 7 })
			{
				await Command(host, $"/fill {wall} {floor} {wall} {floor + 7} casualties_unknown:wood", token);
			}
			foreach (var url in new[] { host, guest })
			{
				var label = (url == host ? "host" : "guest") + " drop clearance";
				context.Read(label, await UntilAsync(() => Chamber(url, "clearance", floor), s => Flag(s, "clear"), label, token));
			}
			var destination = FormattableString.Invariant($"{center + 0.5f},{dropY}");
			await Command(guest, $"/spawncategory {category} {destination}", token);
			var placed = await UntilAsync(() => Pool(host), s => Added(s).Count() == count, "host category items", token);
			categoryItems.UnionWith(Added(placed).Select(row => Text(row, "id")));
			context.Read("scattered category on host", placed);
			Require(categoryItems.Count == count
				&& Added(placed).Select(row => (Number(row, "px"), Number(row, "py"))).Distinct().Count() > 1,
				"category did not scatter separate items");

			var ordinary = Text(Added(placed).First(), "name");
			await Command(host, FormattableString.Invariant($"/summon item {ordinary} {center - 4.5f},{dropY}"), token);
			await Command(host, FormattableString.Invariant($"/summon item plushie {center + 5.5f},{dropY}"), token);
			var controls = await UntilAsync(() => Pool(host), s => Added(s).Count() == count + 2, "individual controls", token);
			context.Read("individual loose controls on host", controls);
			var ids = categoryItems.ToHashSet();
			categoryItems.UnionWith(Added(controls).Select(row => Text(row, "id")));
			Require(categoryItems.Count == count + 2 && Added(controls).Any(row => Text(row, "name") == "plushie"),
				"missing plushie or matching loose item");
			await SettledItems("spawn");

			await Command(guest, $"/tp @s {center} {floor + 2}", token);
			bool InReach(JsonElement row) => ids.Contains(Text(row, "id")) && Flag(row, "reachable");
			var nearby = await UntilAsync(() => Pool(guest), s => Rows(s).Any(InReach), "category pickup range", token);
			var id = Text(Rows(nearby).First(InReach), "id");
			var picked = await Pool(guest, "pickup", id);
			Require(Flag(picked, "held"), "guest failed to pick up the category item");
			await UntilAsync(() => Pool(host), s => Rows(s).All(row => Text(row, "id") != id), "host pickup", token);
			var released = await Pool(guest, "drop", id);
			Require(!Flag(released, "held"), "guest failed to drop the category item");
			context.Read("guest released a category item", released);
			await SettledItems("released");
			releasedId = id;
		}

		async Task ThrowRestoredItem(string id)
		{
			bool Tracked(JsonElement row) => Text(row, "id") == id;
			var origin = Rows(await Pool(host)).Single(Tracked);
			await Command(host, FormattableString.Invariant($"/tp {start} {Number(origin, "px")} {floor + 2}"), token);
			await UntilAsync(() => Pool(guest), s => Rows(s).Any(row => Tracked(row) && Flag(row, "reachable")), "throw pickup range", token);
			Require(Flag(await Pool(guest, "pickup", id), "held"), "guest could not pick up a second time");
			await UntilAsync(() => Pool(host), s => Rows(s).All(row => Text(row, "id") != id), "host pickup before throw", token);
			await Pool(host, "watch", id);
			var launch = await Pool(guest, "throw", id);
			context.Read("guest full-force throw", launch);
			Require(!Flag(launch, "held") && Flag(launch, "continuous") && Number(launch, "forward") >= 30,
				"guest did not launch the item towards the wall");
			// A thrown item can come to rest on the plushie beside the wall.
			// The earlier single-layer floor check still applies before the throw.
			bool Landed(JsonElement row) => Tracked(row) && Number(row, "gravity") > 0 && Number(row, "speed") < 0.15f
				&& Number(row, "px") > center - 6 && Number(row, "px") < center + 7
				&& Number(row, "py") >= floor - 0.25f && Number(row, "py") < floor + 4;
			var landed = await UntilAsync(() => Pool(host), s => Rows(s).Any(Landed), "restored item inside the walls", token);
			var flight = (await Pool(host, "flight", id)).GetProperty("flight");
			context.Read("host flight to right wall at " + (center + 7), flight);
			Require(Number(flight, "steps") > 0 && Number(flight, "forward") >= 30 && Number(flight, "discrete") == 0,
				"host missed the continuous flight");
			Require(Number(flight, "furthest") < center + 7 && Math.Abs(Number(flight, "wallX") - (center + 7)) < 0.1
				&& Number(flight, "wallY") >= floor && Number(flight, "wallY") < floor + 8,
				"host did not observe contact on the inside face of the one-cell wall");
			var stop = Rows(landed).Single(Tracked);
			context.Read("host landing", stop);
			var copy = await UntilAsync(() => Pool(guest), s => Rows(s).Any(row => Landed(row)
				&& Math.Abs(Number(row, "px") - Number(stop, "px")) < 0.25
				&& Math.Abs(Number(row, "py") - Number(stop, "py")) < 0.25), "guest landing matched host", token);
			context.Read("guest landing", Rows(copy).Single(Tracked));
		}

		async Task SettledItems(string stage)
		{
			bool Match(JsonElement state)
			{
				var rows = Rows(state).Where(row => categoryItems.Contains(Text(row, "id"))).ToArray();
				return rows.Length == categoryItems.Count && categoryItems.SetEquals(rows.Select(row => Text(row, "id")))
					&& rows.All(row => Number(row, "gravity") > 0 && Number(row, "speed") < 0.15f
						&& Number(row, "py") >= floor - 0.25f && Number(row, "py") < floor + 1.5f);
			}

			foreach (var url in new[] { host, guest })
			{
				var label = stage + (url == host ? " host" : " member") + " settled items";
				// Continue wakes the saved rigid bodies. A rolling item can take longer to stop
				// than a fresh drop. Keep the same identity, speed, gravity and height checks.
				context.Read(label, await UntilAsync(() => Pool(url), Match, label, token, timeoutSeconds: stage == "restored" ? 40 : 12));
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
