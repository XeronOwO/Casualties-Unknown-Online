using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The console's command projection and its own line buffer come from the same service: the registry
/// answers the commands the player may run (by name) and the buffer keeps what was printed. The row
/// came from the console batch; the recipe reads both from the service the UI reads, never a copy.
/// </summary>
internal sealed class ConsoleCompletionCase : AcceptanceCase
{
	public override string Name => "console-completion";

	public override CaseLeftovers Leaves => CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var registry = await context.RecipeAsync("console-registry", cancellationToken);
		context.Read("registry", registry);
		Require(Boolean(registry, "ok"), "the console registry did not answer: " + Raw(registry));
		Require(Count(registry, "commands") >= 1, "the console offered no commands: " + Raw(registry));
		var names = StringValue(registry, "names").Split(',');
		var description = StringValue(registry, "description");
		Require(description.Length > 0 && description != "console.cmd.help.desc" && description == StringValue(registry, "help"),
			"/hel did not complete to help in the active language: " + Raw(registry));
		Require(Boolean(registry, "canGive") == Boolean(registry, "nbt"),
			"water bottle state completion did not match /give permission: " + Raw(registry));
		Require(names.Contains("help", StringComparer.OrdinalIgnoreCase),
			"the registry does not name the help command: " + Raw(registry));
		Require(names.Contains("players", StringComparer.OrdinalIgnoreCase),
			"the registry does not name the players command: " + Raw(registry));

		var buffer = await context.RecipeAsync("console-read", cancellationToken, ("count", "2"));
		context.Read("buffer", buffer);
		Require(Boolean(buffer, "ok"), "the console buffer did not answer: " + Raw(buffer));
		Require(Count(buffer, "count") >= 1, "the console buffer is empty: " + Raw(buffer));

		// Compare the shipped table with the live dispatcher. The MP3 player must remain accessible without a CUO command.
		var game = await context.RecipeAsync("console-game", cancellationToken);
		context.Read("game", game);
		Require(Boolean(game, "ok"), "the game's own console table did not answer: " + Raw(game));
		var fixedNames = StringValue(game, "names").Split(';').ToHashSet(StringComparer.OrdinalIgnoreCase);
		var utilities = StringValue(game, "local").Split(';').ToHashSet(StringComparer.OrdinalIgnoreCase);
		string[] retired = ["spawncharacter", "dunemode"];
		var missing = fixedNames.Except(utilities).Except(names).Order().ToArray();
		Require(Count(game, "commands") == 48 && fixedNames.Count == 48 && utilities.Count == 16
			&& utilities.Contains("music") && !names.Contains("music") && missing.SequenceEqual(retired.Order()),
			"check native command inventory and routes " + string.Join(", ", missing) + " " + Raw(game));

		var beforeLines = Count(registry, "lines");
		// A console command is typed with the leading slash the console itself documents (`/help`); a bare word is chat,
		// which is why the row sends the line the player sends.
		var unknown = await context.RecipeAsync("console-run", cancellationToken, ("line", "/zzz-not-a-command"));
		context.Read("unknown", unknown);
		Require(Boolean(unknown, "ok"), "the console did not answer an unknown word: " + Raw(unknown));
		Require(StringValue(unknown, "error").Length == 0, "the console threw on an unknown word: " + Raw(unknown));
		Require(!Boolean(unknown, "accepted"), "the console ran a word no command owns: " + Raw(unknown));
		// The answer the player reads is the console's own line, not our recipe's opinion: the service writes
		// `console.command.unknown` when no command owns the first word (`CommandConsoleService.cs:232`).
		Require(Count(unknown, "lines") > beforeLines, "the console said nothing about an unknown word: " + Raw(unknown));
		Require(StringValue(unknown, "key") == "console.command.unknown"
			&& StringValue(unknown, "last") == StringValue(registry, "expectedRefusal")
			&& StringValue(unknown, "last").Contains("zzz-not-a-command", StringComparison.Ordinal),
			"the console did not answer the unknown word with its own refusal: " + Raw(unknown));

		var known = await context.RecipeAsync("console-run", cancellationToken, ("line", "/help"));
		context.Read("known", known);
		Require(Boolean(known, "ok"), "the console did not answer its own help: " + Raw(known));
		Require(Boolean(known, "accepted"), "the console refused its own help command: " + Raw(known));
		Require(Count(known, "lines") > Count(unknown, "lines"), "the help command wrote nothing into the console's buffer: " + Raw(known));
		AssertOwnReply(StringValue(known, "last"), registry);
		var examples = registry!.Value.GetProperty("examples");
		var expected = names.Count(name => name is "examplehost" or "exampleecho" or "exampleweight" or "exampledress" or "machineuse");
		Require(examples.GetArrayLength() == expected && examples.EnumerateArray().All(text =>
			StringValue(known, "last").Contains(text.GetString()!, StringComparison.Ordinal)),
			"example command completions and /help did not share the active catalogue: " + Raw(registry));

		await Task.WhenAll(MeasureAsync(false), MeasureAsync(true));
		await CheckNativeGrantAsync(context, cancellationToken);

		async Task MeasureAsync(bool member)
		{
			var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
			var side = member ? "guest" : "host";
			try
			{
				var rule = !member && names.Contains("gamerule");
				var menu = await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", rule ? "/gamerule remoteBackpackAccess " : "/hel"));
				Require(Boolean(menu, "opened"), side + " did not open the command prompt");
				await CheckLayoutAsync("read", "console");
				if (rule)
				{
					Require(StringValue(menu, "suggestionList").Split('|').Contains("unconscious_or_dead"),
						"the rule menu lost its command tokens: " + Raw(menu));
					await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/gamerule remoteBackpackAccess un"));
					var accepted = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
					Require(StringValue(accepted, "input").TrimEnd() == "/gamerule remoteBackpackAccess unconscious_or_dead",
						"the rule menu did not insert the canonical value: " + Raw(accepted));
					context.Read("rule completion", accepted);
				}

				if (!member)
				{
					Require(Boolean(registry, "canGive"), "the host is missing the give command");
					await CheckCatalogueAsync(context, cancellationToken);
					await CheckItemDraftAsync(context, cancellationToken);
					await CheckDraftFlowAsync(context, names, cancellationToken);
				}

				await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/data get @a[type=cas"));
				var player = await LayoutAsync("hints", cancellationToken);
				context.Read(side + " player type", player);
				Require(Boolean(player, "ok") && player!.Value.GetProperty("labels").GetArrayLength() == 1
					&& player.Value.GetProperty("labels")[0].GetString() == "casualties_unknown:player"
					&& player.Value.GetProperty("descriptions")[0].GetString() is { Length: > 0 } hint
					&& !hint.StartsWith("console.", StringComparison.Ordinal), side + " lost the player type hint: " + Raw(player));
				var typed = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
				Require(StringValue(typed, "input") == "/data get @a[type=casualties_unknown:player", side + " lost the player type");

				await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/data get "));
				var targets = await LayoutAsync("hints", cancellationToken);
				context.Read(side + " data targets", targets);

				Require(Boolean(targets, "ok") && targets!.Value.GetProperty("labels").EnumerateArray().Take(3).Select(l => l.GetString())
					.SequenceEqual(["cursor", "slot", "id"]), side + " lost the item targets: " + Raw(targets));
				var meanings = targets!.Value.GetProperty("descriptions").EnumerateArray().Take(3).Select(d => d.GetString()).ToArray();
				Require(meanings.Length == 3 && meanings.All(d => !string.IsNullOrWhiteSpace(d) && !d.StartsWith("console.", StringComparison.Ordinal)),
					side + " has incomplete item target hints: " + Raw(targets));
				if (StringValue(targets, "language") == "zh")
				{
					Require(meanings.SequenceEqual(["鼠标指向的物品", "按物品栏槽位选择，从 0 开始", "按物品实例 ID 选择"]), side + " showed untranslated item targets: " + Raw(targets));
				}

				var cursor = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
				Require(StringValue(cursor, "input").TrimEnd() == "/data get cursor", side + " inserted the item hint: " + Raw(cursor));
				await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/data get @a[sort="));
				var hints = await LayoutAsync("hints", cancellationToken);
				context.Read(side + " selector hints", hints);

				Require(Boolean(hints, "ok") && hints!.Value.GetProperty("labels").EnumerateArray().Select(l => l.GetString())
					.SequenceEqual(["nearest", "furthest", "random", "arbitrary"]), side + " lost the selector choices: " + Raw(hints));
				var descriptions = hints!.Value.GetProperty("descriptions").EnumerateArray().Select(d => d.GetString()).ToArray();
				Require(descriptions.Length == 4 && descriptions.All(d => !string.IsNullOrWhiteSpace(d) && !d.StartsWith("console.", StringComparison.Ordinal)),
					side + " has incomplete selector translations: " + Raw(hints));
				if (StringValue(hints, "language") == "zh")
				{
					Require(descriptions.SequenceEqual(["从近到远", "从远到近", "随机排列", "保留原有顺序"]), side + " showed untranslated sort hints: " + Raw(hints));
				}

				var sorted = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
				Require(StringValue(sorted, "input") == "/data get @a[sort=nearest", side + " inserted the description: " + Raw(sorted));
				var closed = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
				Require(StringValue(closed, "input") == "/data get @a[sort=nearest]", side + " failed to close the selector: " + Raw(closed));
				var native = member ? await context.MemberRecipeAsync("native-display", cancellationToken)
					: await context.RecipeAsync("native-display", cancellationToken);
				context.Read(side + " native display", native);
				Require(Boolean(native, "ok"), side + " native display mismatch " + Raw(native));
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(6));
				Require(Boolean(await LayoutAsync("close", cleanup.Token), "ok"), side + " could not close the command prompt");
			}

			await CheckLayoutAsync("hud", "network");

			async Task CheckLayoutAsync(string mode, string label)
			{
				using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
				var watch = Stopwatch.StartNew();
				JsonElement? result;
				do
				{
					result = await LayoutAsync(mode, cancellationToken);
				} while (!Boolean(result, "ok") && watch.Elapsed < TimeSpan.FromSeconds(8) && await timer.WaitForNextTickAsync(cancellationToken));
				Require(Boolean(result, "ok"), side + " " + label + " layout failed: " + Raw(result));
				context.Read(side + " " + label + " layout", result);
			}

			Task<JsonElement?> LayoutAsync(string mode, CancellationToken token) => member
				? context.MemberRecipeAsync("console-layout", token, ("mode", mode))
				: context.RecipeAsync("console-layout", token, ("mode", mode));
		}
	}

	private static async Task CheckDraftFlowAsync(CaseContext context, string[] names, CancellationToken token)
	{
		async Task Draft(string text) =>
			await context.Session.ActionAsync(context.Session.HostUrl, "console-ui", token, ("-Text", text));
		Task<JsonElement?> Input(string action) => context.RecipeAsync("console-completion-input", token, ("action", action));

		await Draft("/give @");
		var selected = await Input("tab");
		Require(Boolean(selected, "consumed") && StringValue(selected, "input") == "/give @a", "failed to commit the selector");
		var next = await UntilAsync(() => Input("read"), row => Count(row, "total") == 1 && Count(row, "renderedRows") == 1
			&& StringValue(row, "item") == "@a[" && Boolean(row, "usageVisible"), "single filter continuation", token);
		context.Read("selector after Tab", next);
		var down = await Input("down");
		Require(Boolean(down, "consumed") && Count(down, "total") == 1 && Count(down, "active") == 0
			&& StringValue(down, "item") == "@a[", "Down moved the bracket");
		var opened = await Input("tab");
		Require(StringValue(opened, "input") == "/give @a[" && Count(opened, "total") > 1, "filter keys did not open");

		await Usage("/give @s bandage ");
		if (names.Contains("blueblood"))
		{
			await Usage("/blueblood addvolume ");
			await Draft("/blueblood addvolume 1 @");
			var target = await UntilAsync(() => Input("read"), row => Boolean(row, "usageVisible") && Count(row, "total") >= 3
				&& StringValue(row, "item") == "@a", "blood player selector", token);
			Require(!StringValue(target, "syntax").Contains("position", StringComparison.OrdinalIgnoreCase), "blood still asks for coordinates");
			context.Read("blood player selector", target);
			foreach (var part in new[] { "jam", "casualties_craft:jam" })
			{
				await Draft("/give @s " + part);
				var matches = await Input("read");
				var count = Count(matches, "total");
				for (var i = 0; i < count && StringValue(matches, "item") != "casualties_craft:chipjammer"; i++)
				{
					matches = await Input("down");
				}
				Require(StringValue(matches, "item") == "casualties_craft:chipjammer", "fragment did not find the mod item");
				var accepted = await Input("tab");
				Require(StringValue(accepted, "input") == "/give @s casualties_craft:chipjammer", "fragment inserted the wrong ID");
				context.Read("fragment " + part, accepted);
			}
		}

		async Task Usage(string prefix)
		{
			await Draft(prefix);
			var before = await UntilAsync(() => Input("read"), row => Boolean(row, "usageVisible") && StringValue(row, "syntax").Length > 0,
				"usage before the number", token);
			await Draft(prefix + "1");
			var after = await UntilAsync(() => Input("read"), row => Boolean(row, "usageVisible")
				&& StringValue(row, "syntax") == StringValue(before, "syntax"), "usage after the number", token);
			context.Read("usage with number " + prefix, after);
		}
	}

	private static async Task CheckItemDraftAsync(CaseContext context, CancellationToken token)
	{
		const string id = "casualties_unknown:waterbottle";
		const string draft = "/give @s " + id;
		await context.Session.ActionAsync(context.Session.HostUrl, "console-ui", token, ("-Text", "/give @s waterbottl"));
		var item = await UntilAsync(() => InputAsync("read"), r => StringValue(r, "item") == id
			&& Count(r, "renderedRows") == Count(r, "visible"), "water bottle row", token);
		context.Read("bare path match", item);
		await CompleteAsync(id, draft);
		await InputAsync("state");
		await CompleteAsync("Liquids:", draft + "{Condition:0.5f,Liquids:");
		await InputAsync("contents");
		const string filled = draft + "{Condition:0.5f,Liquids:[{LiquidId:'water',Amount:250f}],Favourited:";
		await CompleteAsync("Favourited:", filled);
		var field = await UntilAsync(() => context.RecipeAsync("console-layout", token, ("mode", "input")),
			r => Count(r, "cursor") == filled.Length && StringValue(r, "input") == filled && Boolean(r, "opened")
				&& r!.Value.GetProperty("candidateX").GetDouble() >= r.Value.GetProperty("left").GetDouble()
				&& r.Value.GetProperty("candidateX").GetDouble() <= r.Value.GetProperty("right").GetDouble(), "scrolled item draft", token);
		context.Read("scrolled item draft", field);

		Task<JsonElement?> InputAsync(string action) => context.RecipeAsync("console-completion-input", token, ("action", action));

		async Task CompleteAsync(string label, string expected)
		{
			var row = await context.RecipeAsync("console-layout", token, ("mode", "hints"));
			context.Read("item row " + label, row);
			Require(Boolean(row, "ok") && row!.Value.GetProperty("labels")[0].GetString() == label,
				"unexpected item label: " + Raw(row));
			var tab = await InputAsync("tab");
			Require(Boolean(tab, "consumed") && StringValue(tab, "input") == expected, "item draft changed: " + Raw(tab));
			context.Read("Tab " + label, tab);
		}
	}

	private static async Task CheckCatalogueAsync(CaseContext context, CancellationToken token)
	{
		const string draft = "/give @s ";
		var menu = await OpenAsync();
		var total = Count(menu, "suggestions");
		var last = StringValue(menu, "lastSuggestion");
		var first = StringValue(menu, "suggestionList").Split('|')[0];
		Require(total > 7 && last.Length > 0 && last != first, "expected a multi-page item catalogue");
		var rendered = await UntilAsync(() => InputAsync("read"), r => Count(r, "total") == total
			&& Count(r, "visible") == 7 && Count(r, "renderedRows") == 7 && StringValue(r, "input") == draft,
			"rendered item suggestions", token);
		await ObserveAsync("initial", 0, draft, first, rendered);
		await GestureAsync("wheel", total - 1, draft, last);
		await GestureAsync("tab", total - 1, draft + last, last);
		await OpenAsync();
		await ObserveAsync("reset", 0, draft, first);
		await GestureAsync("up", total - 1, draft + last, last);
		await GestureAsync("down", 0, draft + first, first);

		Task<JsonElement> OpenAsync() => context.Session.ActionAsync(context.Session.HostUrl, "console-ui", token, ("-Text", draft));
		Task<JsonElement?> InputAsync(string action) => context.RecipeAsync("console-completion-input", token, ("action", action));

		async Task GestureAsync(string action, int active, string input, string item)
		{
			var result = await InputAsync(action);
			Require(Boolean(result, "ok"), "could not handle " + action + ": " + Raw(result));
			await ObserveAsync(action, active, input, item, result);
		}

		async Task ObserveAsync(string step, int active, string input, string item, JsonElement? current = null)
		{
			var expectedFirst = active == 0 ? 0 : total - 7;
			var expectedSelection = input == draft ? -1 : active;
			var result = current ?? await InputAsync("read");
			Require(Count(result, "total") == total && Count(result, "visible") == 7 && Count(result, "first") == expectedFirst
				&& Count(result, "active") == active && Count(result, "selected") == expectedSelection
				&& StringValue(result, "item") == item && StringValue(result, "input") == input,
				step + " did not preserve the expected visible completion state: " + Raw(result));
			if (step == "wheel")
			{
				Require(Boolean(result, "consumed") && Boolean(result, "transcriptUnchanged"),
					"wheel input was not consumed by the suggestion list: " + Raw(result));
			}
			if (step == "tab")
			{
				Require(StringValue(result, "accepted") == input, "Tab did not accept the pointed suggestion: " + Raw(result));
			}

			context.Read("catalogue " + step, result);
		}
	}

	private static void AssertOwnReply(string text, JsonElement? registry)
	{
		var speaker = StringValue(registry, "speaker");
		Require(speaker.Length > 1 && text.Length > 0 && !text.StartsWith(speaker, StringComparison.Ordinal),
			"unexpected speaker on the issuing console " + text);
	}

	private static async Task CheckNativeGrantAsync(CaseContext context, CancellationToken token)
	{
		var rules = await context.RecipeAsync("host-rules-read", token);
		var initial = await NativeAsync("read", token);
		Require(Boolean(rules, "ok") && Boolean(initial, "ok") && !Boolean(initial, "active") && !Boolean(initial, "opened"),
			"expected both command surfaces closed before the native permission check");
		var enable = !Boolean(rules, "allowMemberCheatVerbs");
		var granted = false;
		var aliasAdded = false;
		try
		{
			if (enable)
			{
				await HostAsync("/gamerule allowMemberCheatVerbs true", "rules.answer.now", token);
			}

			await UntilAsync(() => context.MemberRecipeAsync("host-rules-read", token),
				r => Boolean(r, "announced") && Boolean(r, "allowMemberCheatVerbs"), "member command rule", token);
			var before = await context.MemberRecipeAsync("console-registry", token);
			Require(Boolean(before, "ok"), "missing member command registry");
			if (!Boolean(before, "canGive"))
			{
				await HostAsync("/op " + context.MemberId, "admin.answer.granted", token);
				granted = true;
				await WaitGrantAsync(true, token);
			}

			var slash = await context.MemberRecipeAsync("console-run", token, ("line", "/help tp"));
			Require(StringValue(slash, "key") == "console.help.command", "member slash help refused: " + Raw(slash));
			AssertOwnReply(StringValue(slash, "last"), before);
			Require(Boolean(await NativeAsync("toggle", token), "active"), "member native console did not open");
			var native = await NativeAsync("help tp", token);
			context.Read("granted member native help", native);
			Require(Boolean(native, "active") && !Boolean(native, "opened") && Boolean(native, "inputCleared")
				&& Count(native, "historyDelta") == 1 && Count(native, "lineDelta") == 1 && Count(native, "nativeLogDelta") >= 1
				&& StringValue(native, "lastKey") == "console.help.command" && StringValue(native, "lastLine") == StringValue(slash, "last")
				&& StringValue(native, "nativeLastLog").Contains("/tp", StringComparison.Ordinal), "native and slash help differed: " + Raw(native));

			var local = await NativeAsync("log CUO_local_check", token);
			context.Read("native local command attribution", local);
			var label = StringValue(before, "speaker");
			Require(StringValue(local, "nativeLastLog").EndsWith("CUO_local_check", StringComparison.Ordinal)
				&& !StringValue(local, "nativeLastLog").Contains(label, StringComparison.Ordinal)
				&& Count(local, "lineDelta") == 0, "local log was duplicated or attributed incorrectly " + Raw(local));

			var initialDigest = StringValue(initial, "configDigest");
			var initialAliases = Count(initial, "customCommandCount");
			var alias = await NativeAsync("addcustomcommand help_tp CUO_test_alias help_tp", token);
			Require(Boolean(alias, "ok"), "could not add the owned temporary help alias: " + Raw(alias));
			aliasAdded = true;
			Require(Count(alias, "customCommandCount") == initialAliases + 1,
				"the temporary help alias did not appear exactly once: " + Raw(alias));
			var repeated = await NativeAsync("repeat 1 0 help_tp", token);
			context.Read("granted member native repeat", repeated);
			Require(Boolean(repeated, "active") && !Boolean(repeated, "opened") && Boolean(repeated, "inputCleared")
				&& StringValue(repeated, "lastHistory") == "repeat 1 0 help_tp" && Count(repeated, "historyDelta") == 1
				&& Count(repeated, "lineDelta") == 1 && StringValue(repeated, "lastKey") == StringValue(slash, "key")
				&& StringValue(repeated, "lastLine") == StringValue(slash, "last")
				&& StringValue(repeated, "nativeLastLog").Contains("/tp", StringComparison.Ordinal),
				"granted native repeat did not dispatch exactly one matching CUO help answer: " + Raw(repeated));
			var restoredAlias = await NativeAsync("removecustomcommand help_tp", token);
			Require(Boolean(restoredAlias, "ok"), "temporary native alias did not remove: " + Raw(restoredAlias));
			aliasAdded = false;
			Require(Count(restoredAlias, "customCommandCount") == initialAliases
				&& StringValue(restoredAlias, "configDigest") == initialDigest,
				"temporary native alias did not restore the original settings state: " + Raw(restoredAlias));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(12));
			try
			{
				if (aliasAdded)
				{
					var removed = await NativeAsync("removecustomcommand help_tp", cleanup.Token);
					Require(Boolean(removed, "ok"), "temporary native alias did not clean up: " + Raw(removed));
				}

				if (Boolean(await NativeAsync("read", cleanup.Token), "active"))
				{
					var closed = await NativeAsync("toggle", cleanup.Token);
					Require(Boolean(closed, "ok") && !Boolean(closed, "active"), "native console did not close");
				}
			}
			finally
			{
				try
				{
					if (granted)
					{
						await HostAsync("/deop " + context.MemberId, "admin.answer.revoked", cleanup.Token);
						await WaitGrantAsync(false, cleanup.Token);
					}
				}
				finally
				{
					if (enable)
					{
						await HostAsync("/gamerule allowMemberCheatVerbs false", "rules.answer.now", cleanup.Token);
						await UntilAsync(() => context.MemberRecipeAsync("host-rules-read", cleanup.Token),
							r => Boolean(r, "forbidsMemberCheatVerbs"), "restore member command rule", cleanup.Token);
					}
				}
			}
		}

		Task<JsonElement?> NativeAsync(string line, CancellationToken ct) => context.MemberRecipeAsync("native-console-route", ct, ("line", line));
		Task WaitGrantAsync(bool value, CancellationToken ct) => UntilAsync(() => context.MemberRecipeAsync("console-registry", ct),
			r => Boolean(r, "ok") && Boolean(r, "canGive") == value, "member grant " + value, ct);

		async Task HostAsync(string line, string key, CancellationToken ct)
		{
			var answer = await context.RecipeAsync("console-run", ct, ("line", line));
			context.Read(key + " " + line.Split(' ')[^1], answer);
			Require(StringValue(answer, "key") == key, "host did not apply " + line + ": " + Raw(answer));
		}
	}

	private static async Task<JsonElement?> UntilAsync(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> matches, string step, CancellationToken token)
	{
		var watch = Stopwatch.StartNew();
		JsonElement? result;
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		do
		{
			result = await read();
			if (matches(result))
			{
				return result;
			}
		} while (watch.Elapsed < TimeSpan.FromSeconds(5) && await timer.WaitForNextTickAsync(token));

		throw new AssertionException("Timed out waiting for " + step + ": " + Raw(result));
	}

	private static int Count(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.Number
			? value.GetInt32()
			: -1;

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static string StringValue(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
