using System;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Capture the name when the line arrives, before a rename or departure changes the roster.</summary>
internal readonly record struct ConsolePlayerName(string? Name, string FallbackKey)
{
	internal static ConsolePlayerName Capture(ISessionControl session, ulong id)
	{
		var local = id != 0 && id == session.LocalSteamId;
		var name = local ? session.LocalDisplayName : session.TryGetMember(id, out var member) ? member.DisplayName : null;
		name = name?.Trim().Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
		if (id == 0 || string.IsNullOrEmpty(name) || name == $"player-{id:X}")
		{
			name = null;
		}

		if (name is not null && ((!local && CommandMemberTargets.SameName(session.LocalDisplayName, name))
			|| CommandMemberTargets.Peers(session).Any(p => p.SteamId != id && CommandMemberTargets.SameName(p.DisplayName, name))))
		{
			name = $"{name} ({id})";
		}

		return new(name, id != 0 && id == session.HostSteamId ? "common.role_host" : "ui.unknown_player");
	}

	internal string Render(Func<string, string> lookup) => Name ?? lookup(FallbackKey);

	internal string Label(ILocalizationService? language) => Name ?? language?.T(FallbackKey) ?? LocalizationCatalog.English[FallbackKey];

	// These catalogue arguments are peer IDs on the wire, not display names. Only resolve the
	// declared player field: an item, a count or even a nickname can contain the same digits.
	internal static ConsoleLineArguments? Bind(ISessionControl session, string key, ref string[] args)
	{
		var index = key switch
		{
			"native.applied" or "command.owner_failed" or "command.owner_timeout" => 1,
			"heal.answer.reset_applied" or "heal.answer.refused_for"
				or "kill.answer.applied" or "kill.answer.refused_for"
				or "give.answer.refused_malformed" or "give.answer.refused_target_not_in_world"
				or "give.answer.refused_no_snapshot" or "give.answer.refused_target_dead"
				or "spectator.answer.watching" or "admin.answer.already_op" or "admin.answer.not_connected"
				or "admin.answer.already_granted" or "admin.answer.not_granted" => 0,
			"give.answer.slot" or "give.answer.worn_container" or "give.answer.carried_container" or "give.answer.dropped" or "give.answer.quantity" => 2,
			_ => -1,
		};
		if (index < 0 || args.Length <= index || !ulong.TryParse(args[index], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
		{
			return null;
		}

		var player = Capture(session, id);
		string[] display = [.. args];
		display[index] = player.Label(null);
		args = display;
		if (key == "heal.answer.reset_applied" && display.Length == 4)
		{
			return lookup =>
			{
				var details = display[1] == "1" ? " " + lookup("heal.answer.clause_revived") : "";
				if (display[2] != "0")
				{
					details += " " + string.Format(CultureInfo.InvariantCulture, lookup("heal.answer.clause_limbs_restored"), display[2]);
				}

				if (display[3] == "1")
				{
					details += " " + lookup("heal.answer.clause_hollow_cleared");
				}

				return [player.Render(lookup), details];
			};
		}

		if (player.Name is not null)
		{
			return null;
		}

		return lookup =>
		{
			object?[] values = [.. display];
			values[index] = player.Render(lookup);
			return values;
		};
	}
}
