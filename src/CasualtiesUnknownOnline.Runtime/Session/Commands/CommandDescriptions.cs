using System;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Read metadata in the current language, always using the canonical name, even for aliases.</summary>
internal static class CommandDescriptions
{
	internal static string Of(ILocalizationService? language, CommandDefinition command)
	{
		if (language is null)
		{
			return command.Description;
		}

		var name = command.Name;
		if (command.OwnerModId is { } owner)
		{
			return ModText(language, command.Contract?.DescriptionKey ?? $"{owner}.cmd.{name}.desc", command.Description);
		}

		return Resolve(language.T($"console.cmd.{name}.desc"), $"console.cmd.{name}.desc", command.Description);
	}

	internal static string UsageOf(ILocalizationService? language, CommandDefinition command)
	{
		if (language is null)
		{
			return command.Usage;
		}

		var name = command.Name;
		if (command.OwnerModId is { } owner)
		{
			return ModText(language, $"{owner}.cmd.{name}.usage", command.Usage);
		}

		return Resolve(language.T($"console.cmd.{name}.usage"), $"console.cmd.{name}.usage", command.Usage);
	}

	private static string ModText(ILocalizationService language, string key, string fallback) =>
		Resolve(language.T(key), key, fallback);

	private static string Resolve(string text, string key, string fallback) =>
		string.IsNullOrWhiteSpace(text) || string.Equals(text, key, StringComparison.Ordinal) ? fallback : text;
}
