using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Configuration;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>
/// The text form of one host rule's value: what the console's <c>/gamerule</c> verb answers for a
/// query and accepts for a write, and the names its refusal lists.
///
/// <para>
/// It exists because the console speaks the player's spelling while the config carries typed values.
/// One place owns both directions, so a value the verb prints is a value it accepts back, and a
/// refusal names exactly the set the parser reads. The two three-way sets' choices are DERIVED from
/// the text forms the config itself uses (<see cref="RemoteBackpackAccessText"/>,
/// <see cref="NativeBindingParityText"/>), not restated, so a level added to either closed set cannot
/// leave the console behind; a flag's two names are its own and need no such derivation.
/// </para>
///
/// <para>
/// Matching is ordinal: the console's arguments follow Minecraft's case-sensitive grammar, so an
/// accepted text is always the canonical spelling and no two spellings of one value exist.
/// </para>
/// </summary>
public static class HostRuleValueText
{
	private static readonly IReadOnlyList<string> FlagChoices = ["true", "false"];

	private static readonly IReadOnlyDictionary<NativeBindingParity, string> ParityText = Enum
		.GetValues(typeof(NativeBindingParity))
		.Cast<NativeBindingParity>()
		.ToDictionary(value => value, NativeBindingParityText.Format);

	private static readonly IReadOnlyList<string> ParityChoices = [.. ParityText.OrderBy(pair => (int)pair.Key).Select(pair => pair.Value)];

	private static readonly IReadOnlyDictionary<RemoteBackpackAccess, string> AccessText = Enum
		.GetValues(typeof(RemoteBackpackAccess))
		.Cast<RemoteBackpackAccess>()
		.ToDictionary(value => value, RemoteBackpackAccessText.Format);

	private static readonly IReadOnlyList<string> AccessChoices = [.. AccessText.OrderBy(pair => (int)pair.Key).Select(pair => pair.Value)];

	private static readonly IReadOnlyDictionary<ManualWorldSpeedAccess, string> ManualWorldSpeedText = Enum
		.GetValues(typeof(ManualWorldSpeedAccess))
		.Cast<ManualWorldSpeedAccess>()
		.ToDictionary(value => value, ManualWorldSpeedAccessText.Format);

	private static readonly IReadOnlyList<string> ManualWorldSpeedChoices = [.. ManualWorldSpeedText.OrderBy(pair => (int)pair.Key).Select(pair => pair.Value)];

	private static readonly IReadOnlyList<string> SleepAccelerationChoices =
		[.. Enum.GetValues(typeof(SleepAccelerationMode)).Cast<SleepAccelerationMode>().Select(SleepAccelerationText.Format)];

	/// <summary>
	/// The value names a rule of this row's kind accepts, in the order a refusal lists them. A numeric
	/// rule has no names — its accepted set is the row's range, which the refusal states instead.
	/// </summary>
	public static IReadOnlyList<string> Choices(HostRuleCensus.Row row) => row.Kind switch
	{
		HostRuleKind.Boolean => FlagChoices,
		HostRuleKind.Parity => ParityChoices,
		HostRuleKind.Access => AccessChoices,
		HostRuleKind.ManualWorldSpeed => ManualWorldSpeedChoices,
		HostRuleKind.SleepAcceleration => SleepAccelerationChoices,
		_ => [],
	};

	/// <summary>
	/// The choices to HAND BepInEx's <c>AcceptableValueList</c>: the same set as <see cref="Choices"/>,
	/// with the row's <see cref="HostRuleCensus.Row.ConservativeValue"/> FIRST, because BepInEx replaces a
	/// config text the list does not accept with the list's FIRST entry — so the first entry is what a typo
	/// or a different capitalisation clamps to. It must be the rule's declared fallback, never the open
	/// level; for parity that fallback is the documented default (warn), so a miscased <c>require</c>
	/// becomes warn rather than refusing. The console's own order stays <see cref="Choices"/>; only the
	/// config binding reorders. A row that declares a fallback outside its own choices is a census defect,
	/// not a runtime fallback: it throws.
	/// </summary>
	public static IReadOnlyList<string> ChoicesForClamp(HostRuleCensus.Row row)
	{
		var choices = Choices(row);
		if (row.ConservativeValue is not { Length: > 0 } conservative)
		{
			return choices;
		}

		if (!choices.Contains(conservative, StringComparer.Ordinal))
		{
			throw new InvalidOperationException(
				$"host rule '{row.Name}' declares conservative value '{conservative}', which is not one of its choices");
		}

		return [conservative, .. choices.Where(choice => !string.Equals(choice, conservative, StringComparison.Ordinal))];
	}

	/// <summary>
	/// Parses <paramref name="text"/> as the value of the rule <paramref name="row"/> describes.
	/// <paramref name="value"/> is the canonical text a write takes (and a query prints); a refusal
	/// names the accepted set — the value names, or the numeric rule's range.
	/// </summary>
	public static bool TryParse(HostRuleCensus.Row row, string text, out string value, out string? error)
	{
		var choices = Choices(row);
		if (choices.Count > 0)
		{
			if (choices.Contains(text, StringComparer.Ordinal))
			{
				value = text;
				error = null;
				return true;
			}

			value = "";
			error = $"'{text}' is not one of {string.Join(", ", choices)}.";
			return false;
		}

		if (row.Kind == HostRuleKind.Number)
		{
			if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
				&& row.Range is { } range
				&& number >= range.Minimum
				&& number <= range.Maximum)
			{
				value = FormatNumber(number);
				error = null;
				return true;
			}

			value = "";
			error = row.Range is { } accepted
				? $"'{text}' is not a number between {FormatNumber(accepted.Minimum)} and {FormatNumber(accepted.Maximum)}."
				: $"'{text}' is not a number.";
			return false;
		}

		value = "";
		error = $"Host rule '{row.Name}' has no value shape.";
		return false;
	}

	/// <summary>Only grammar literals travel. Both the typing client and the host can reject the same value.</summary>
	internal static ConsoleAnswer RefuseValue(HostRuleCensus.Row row, string text, string? error)
	{
		var fallback = $"Game rule {row.Name}: {error}";
		var choices = Choices(row);
		if (choices.Count > 0)
		{
			return ConsoleAnswer.Refused(fallback, "rules.answer.refused_choice", row.Name, text, string.Join(", ", choices));
		}

		return row.Range is { } range
			? ConsoleAnswer.Refused(fallback, "rules.answer.refused_number", row.Name, text, FormatNumber(range.Minimum), FormatNumber(range.Maximum))
			: ConsoleAnswer.Refused(fallback, "rules.answer.refused_value", row.Name);
	}

	/// <summary>The value in force, in the form a write of the same value would accept.</summary>
	public static string Describe(HostRuleSet rules, HostRuleCensus.Row row) => row.Kind switch
	{
		HostRuleKind.Boolean => rules.Boolean(row.Id) ? "true" : "false",
		HostRuleKind.Number => FormatNumber(rules.Number(row.Id)),
		HostRuleKind.Parity => ParityText[rules.Parity(row.Id)],
		HostRuleKind.Access => AccessText[rules.Access(row.Id)],
		HostRuleKind.ManualWorldSpeed => ManualWorldSpeedAccessText.Format(rules.ManualWorldSpeedPermission),
		HostRuleKind.SleepAcceleration => SleepAccelerationText.Format(rules.SleepAcceleration),
		_ => throw new ArgumentOutOfRangeException(nameof(row), row.Kind, "host rule has no value shape"),
	};

	/// <summary>The invariant round-trip form: what the parser reads back as the same number.</summary>
	public static string FormatNumber(float value) => value.ToString("R", CultureInfo.InvariantCulture);
}
