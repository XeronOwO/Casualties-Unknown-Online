using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The game applies the selected preset to the live run settings. Read the
/// native catalogue and compare the live values with the game's preset.
/// </summary>
internal sealed class RunSettingsCase : AcceptanceCase
{
	private static readonly string[] Sample =
		["bleedrate", "infectionspeed", "lootmultiplier", "metabolismrate", "healingrate", "attackdamage", "timelimit", "startingsupplies"];

	public override string Name => "run-settings";

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = await context.Session.ActionAsync(context.Session.HostUrl, "state", cancellationToken).ConfigureAwait(false);
		Require(Boolean(host, "inWorld"), "the host has no live settings table: " + Raw(host));

		var catalogue = await context.RecipeAsync("run-settings-list", cancellationToken).ConfigureAwait(false);
		context.Read("catalogue", catalogue);
		Require(Boolean(catalogue, "ok"), "the game's own run-settings catalogue was not read: " + Raw(catalogue));
		var declared = Number(catalogue, "count");
		Require(declared >= 50, $"the game's own settings list holds only {declared} entries");
		foreach (var name in new[] { "bleedrate", "infectionspeed", "startingsupplies" })
		{
			Require(Text(catalogue, "names").Contains(name, StringComparison.Ordinal), $"the catalogue names no '{name}': {Text(catalogue, "names")}");
		}

		Require(Text(catalogue, "presets").Contains("normal", StringComparison.Ordinal), "the game's preset list holds no 'normal': " + Raw(catalogue));
		var preset = await context.RecipeAsync("run-preset-map", cancellationToken, ("preset", "normal")).ConfigureAwait(false);
		context.Read("preset", preset);
		Require(Boolean(preset, "ok"), "the game's own 'normal' preset was not read: " + Raw(preset));
		var presetValues = Split(Text(preset, "values"));
		Require(presetValues.Count >= 40, $"the 'normal' preset carries only {presetValues.Count} value(s)");

		var applied = await context.RecipeAsync("run-preset", cancellationToken, ("preset", "normal")).ConfigureAwait(false);
		context.Read("applied", applied);
		Require(Boolean(applied, "ok"), "the preset was not applied through the game's own path: " + Raw(applied));

		var run = await ReadSampleAsync(context, cancellationToken).ConfigureAwait(false);
		foreach (var name in Sample)
		{
			Require(
				presetValues.TryGetValue(name, out var expected) && run.TryGetValue(name, out var actual) && Same(actual, expected),
				$"the run holds {name}={Said(run, name)} where the game's own preset says {Said(presetValues, name)}");
		}
	}

	private static async Task<Dictionary<string, string>> ReadSampleAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var read = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var name in Sample)
		{
			var entry = await context.RecipeAsync("run-setting-read", cancellationToken, ("key", name)).ConfigureAwait(false);
			if (entry is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("value", out var text))
			{
				read[name] = text.GetString() ?? "";
			}
		}

		return read;
	}

	private static Dictionary<string, string> Split(string text)
	{
		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var pair in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
		{
			var split = pair.IndexOf('=', StringComparison.Ordinal);
			if (split > 0)
			{
				values[pair[..split]] = pair[(split + 1)..];
			}
		}

		return values;
	}

	private static bool Same(string actual, string expected) =>
		double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
		&& double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var right)
			? Math.Abs(left - right) < 0.0001
			: string.Equals(actual, expected, StringComparison.Ordinal);

	private static string Said(Dictionary<string, string> values, string name) =>
		values.TryGetValue(name, out var value) ? value : "(missing)";

	private static string Raw(JsonElement? reading) => reading?.GetRawText() ?? "null";

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? ""
			: "";

	private static double Number(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.Number
		&& value.TryGetDouble(out var number)
			? number
			: 0;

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
