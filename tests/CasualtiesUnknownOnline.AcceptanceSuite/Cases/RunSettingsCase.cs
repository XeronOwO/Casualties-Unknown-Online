using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Check Desolate with the native Endless toggle, then exercise knockdown in that world.</summary>
internal sealed class RunSettingsCase : AcceptanceCase
{
	private static readonly string[] Sample =
		["endless", "baselootdensity", "basetrapdensity", "ambientlight", "timelimit", "startingsupplies", "temperatureoffset", "allowlayerendmovement", "eldercount"];

	public override string Name => "run-settings";

	public override CaseCost Cost => CaseCost.NewWorld;

	public override bool StartsOwnWorld => true;
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var normal = await ReadPresetAsync(context, "normal", cancellationToken).ConfigureAwait(false);
		var desolate = await ReadPresetAsync(context, "desolate", cancellationToken).ConfigureAwait(false);
		foreach (var (key, value) in desolate)
		{
			normal[key] = value;
		}

		normal["endless"] = bool.TrueString;
		context.Note(await context.Session.StartFreshRunAsync(cancellationToken, "desolate", enableSetting: "endless").ConfigureAwait(false));
		await StartingSuppliesCase.CheckMemberKitAsync(context, cancellationToken).ConfigureAwait(false);
		await ExtraChallengesCase.CheckPairAsync(context, "desolate + endless", "1111111", cancellationToken);
		foreach (var key in Sample)
		{
			var host = await context.RecipeAsync("run-setting-read", cancellationToken, ("key", key)).ConfigureAwait(false);
			var member = await context.MemberRecipeAsync("run-setting-read", cancellationToken, ("key", key)).ConfigureAwait(false);
			context.Read($"host:{key}", host);
			context.Read($"member:{key}", member);
			if (!normal.TryGetValue(key, out var expected)
				|| !Same(Text(host, "value"), expected) || !Same(Text(member, "value"), expected))
			{
				throw new AssertionException($"Desolate with Endless expects {key}={expected}; host={host}; member={member}");
			}
		}
		await TrapContactCase.CheckKnockdownAsync(context, cancellationToken);
	}

	private static async Task<Dictionary<string, string>> ReadPresetAsync(CaseContext context, string name, CancellationToken cancellationToken)
	{
		var preset = await context.RecipeAsync("run-preset-map", cancellationToken, ("preset", name)).ConfigureAwait(false);
		context.Read($"preset:{name}", preset);
		var values = Text(preset, "values");
		if (values.Length == 0)
		{
			throw new AssertionException($"Could not read the native preset {name}: {preset}");
		}

		return values.Split(';', StringSplitOptions.RemoveEmptyEntries)
			.Select(pair => pair.Split('=', 2))
			.ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
	}

	private static bool Same(string actual, string expected) =>
		double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
		&& double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var right)
			? Math.Abs(left - right) < 0.0001
			: string.Equals(actual, expected, StringComparison.Ordinal);

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.String
			? value.GetString() ?? ""
			: "";
}
