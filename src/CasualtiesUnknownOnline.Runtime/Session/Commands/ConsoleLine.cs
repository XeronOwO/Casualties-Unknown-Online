using System;
using System.Collections.Generic;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

internal delegate object?[] ConsoleLineArguments(Func<string, string> lookup);

/// <summary>
/// One immutable line in the command-console output buffer. The buffer is owned
/// by <see cref="CommandConsoleService"/>; the UI only reads this projection.
/// <see cref="CreatedAtUtcTicks"/> lets the UI apply the fade policy without
/// owning Runtime timing state.
///
/// <see cref="Notifiable"/> separates "a line the player should be interrupted
/// by" from "a line that belongs in the history": the closed console shows only
/// its newest few lines as transient notifications, and a report that pushes one
/// line per lost item would flush every other notice out of that window while
/// saying the same thing five times over. A report's detail lines are therefore
/// history-only; its headline is the notification
/// (<see cref="ConsoleNotificationPolicy"/> applies the rule).
/// </summary>
public sealed record ConsoleLine(ConsoleLineKind Kind, string Text, long CreatedAtUtcTicks, bool Notifiable = true, string? Key = null, IReadOnlyList<string>? Args = null)
{
	// Reports can contain terms that also depend on the reader's language.
	internal ConsoleLineArguments? LocalizedArgs { get; init; }

	// Only the command's reply path sets this. System reports and chat keep their own speakers.
	internal ConsolePlayerName? Issuer { get; init; }

	internal string Attribute(string message, Func<string, string>? lookup)
	{
		if (Issuer is not { } player)
		{
			return message;
		}

		string Localize(string key) => lookup?.Invoke(key) ?? Localization.LocalizationCatalog.English[key];
		var format = Localize("console.chat.public");
		return string.Format(CultureInfo.InvariantCulture, format, player.Render(Localize), message);
	}

	public string Render(string template, Func<string, string>? lookup = null)
	{
		if (string.IsNullOrWhiteSpace(template) || template == Key)
		{
			return Text;
		}

		try
		{
			var args = LocalizedArgs is not null && (lookup is not null || Key == "heal.answer.reset_applied")
				? LocalizedArgs(lookup ?? (key => Localization.LocalizationCatalog.English[key]))
				: Args is null ? [] : [.. Args];
			return Attribute(string.Format(CultureInfo.InvariantCulture, template, args), lookup);
		}
		catch (FormatException)
		{
			// A mod or a relayed answer can supply fewer arguments than the current catalogue expects.
			return Text;
		}
	}
}
