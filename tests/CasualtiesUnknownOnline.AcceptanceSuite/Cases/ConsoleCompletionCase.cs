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

		// The player's rule, as the game itself frames it: a console command acts on the local client only (design page
		// `docs/design/game/console-and-save.md`), and an unknown word is refused by the console rather than thrown. Our
		// console is its own catalogue, not the game's table — read both so the report shows the difference — and the row
		// judges what our console promises: its own answer for a word it knows, and a refusal (not a crash) for one it
		// does not.
		var game = await context.RecipeAsync("console-game", cancellationToken);
		context.Read("game", game);
		Require(Boolean(game, "ok"), "the game's own console table did not answer: " + Raw(game));
		Require(Count(game, "commands") > 0, "the game's own console table is empty: " + Raw(game));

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
		var examples = registry!.Value.GetProperty("examples");
		var expected = names.Count(name => name is "examplehost" or "exampleecho" or "exampleweight" or "exampledress" or "machineuse");
		Require(examples.GetArrayLength() == expected && examples.EnumerateArray().All(text =>
			StringValue(known, "last").Contains(text.GetString()!, StringComparison.Ordinal)),
			"example command completions and /help did not share the active catalogue: " + Raw(registry));

		await Task.WhenAll(MeasureAsync(false), MeasureAsync(true));

		async Task MeasureAsync(bool member)
		{
			var url = member ? context.Session.MemberUrl : context.Session.HostUrl;
			var side = member ? "guest" : "host";
			try
			{
				var rule = !member && names.Contains("gamerule");
				var menu = await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", rule ? "/gamerule remote_backpack_access " : "/hel"));
				Require(Boolean(menu, "opened"), side + " did not open the command prompt");
				await CheckLayoutAsync("read", "console");
				if (rule)
				{
					Require(StringValue(menu, "suggestionList").Split('|').Contains("unconscious_or_dead"),
						"the rule menu lost its command tokens: " + Raw(menu));
					await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/gamerule remote_backpack_access un"));
					var accepted = await context.Session.ActionAsync(url, "console-accept", cancellationToken);
					Require(StringValue(accepted, "input").TrimEnd() == "/gamerule remote_backpack_access unconscious_or_dead",
						"the rule menu did not insert the canonical value: " + Raw(accepted));
					lock (context.Readings)
					{
						context.Read("rule completion", accepted);
					}
				}

				await context.Session.ActionAsync(url, "console-ui", cancellationToken, ("-Text", "/data get "));
				var targets = await LayoutAsync("hints", cancellationToken);
				lock (context.Readings)
				{
					context.Read(side + " data targets", targets);
				}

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
				lock (context.Readings)
				{
					context.Read(side + " selector hints", hints);
				}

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
				lock (context.Readings)
				{
					context.Read(side + " native display", native);
				}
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
				lock (context.Readings)
				{
					context.Read(side + " " + label + " layout", result);
				}
			}

			Task<JsonElement?> LayoutAsync(string mode, CancellationToken token) => member
				? context.MemberRecipeAsync("console-layout", token, ("mode", mode))
				: context.RecipeAsync("console-layout", token, ("mode", mode));
		}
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
