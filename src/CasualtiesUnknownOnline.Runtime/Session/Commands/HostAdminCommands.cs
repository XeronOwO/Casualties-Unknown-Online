using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Localization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The host-administration command group: <c>/kick</c>, <c>/ban</c>, <c>/unban</c>. It is
/// its own owner because it is a separate responsibility — mutating the session's
/// MEMBERSHIP — and because a command group is how the console grows: the registry
/// discovers a new group's <see cref="ConsoleCommandAttribute"/> methods from the owner it
/// is handed, so adding commands never means growing <see cref="CommandConsoleService"/>
/// past the architecture gate.
///
/// <para>
/// Every verb here is <see cref="CommandPermission.HostOnly"/> and the membership services
/// behind them refuse a non-host again, so a permission bug cannot become a removal. The
/// host rules are NOT here: <c>/gamerule</c> is a cheat-family verb with its own gate and
/// its own command group (<see cref="HostRuleCommands"/>), because a member the host grants
/// may change a rule through the host — a permission this group's host-only verbs do not
/// share. Every answer names its kind, so a refusal ("unknown member", "could not ban")
/// prints in the error colour.
/// </para>
/// </summary>
internal sealed class HostAdminCommands(
	IHostBanService hostBans,
	ISessionControl session,
	ILocalizationService language) : IConsoleCommandGroup
{
	private readonly IHostBanService _hostBans = hostBans;
	private readonly ISessionControl _session = session;

	private static IReadOnlyList<CommandSyntax> MemberSyntax { get; } = [new(CommandArgument.Value("member", CommandArgumentKind.PlayerOrSteamId))];

	private static IReadOnlyList<CommandSyntax> BannedSyntax { get; } = [new(CommandArgument.Value("steamId", CommandArgumentKind.SteamId))];

	[ConsoleCommand("kick", "Host only: kick a member by player ID or unique display name.", CommandPermission.HostOnly, "/kick <playerId|displayName>", Syntax = nameof(MemberSyntax))]
	internal ConsoleAnswer Kick(IReadOnlyList<string> args)
	{
		if (CommandMemberTargets.Resolve(_session, args[1], out var steamId) is { } refusal)
		{
			return refusal;
		}

		var name = ConsolePlayerName.Capture(_session, steamId).Label(language);
		if (!_session.KickMember(steamId, "kicked via console"))
		{
			return ConsoleAnswer.Refused($"Could not kick {name}.", "admin.answer.refused_kick", name);
		}

		return ConsoleAnswer.Ok($"Kicked member {name}.", "admin.answer.kicked", name);
	}

	[ConsoleCommand("ban", "Host only: ban a member by player ID or unique display name.", CommandPermission.HostOnly, "/ban <playerId|displayName>", Syntax = nameof(MemberSyntax))]
	internal ConsoleAnswer Ban(IReadOnlyList<string> args)
	{
		if (CommandMemberTargets.Resolve(_session, args[1], out var steamId) is { } refusal)
		{
			return refusal;
		}

		var name = ConsolePlayerName.Capture(_session, steamId).Label(language);
		if (!_hostBans.Ban(steamId, "banned via console"))
		{
			return ConsoleAnswer.Refused($"Could not ban {name}.", "admin.answer.refused_ban", name);
		}

		return ConsoleAnswer.Ok($"Banned member {name}.", "admin.answer.banned", name);
	}

	[ConsoleCommand("unban", "Host only: unban a player ID.", CommandPermission.HostOnly, "/unban <playerId>", Syntax = nameof(BannedSyntax))]
	internal ConsoleAnswer Unban(IReadOnlyList<string> args)
	{
		if (!CommandMemberTargets.TryParseSteamId(args[1], out var steamId))
		{
			return ConsoleAnswer.Refused("Choose a player from the ban list.", "admin.answer.refused_not_a_number");
		}

		if (!_hostBans.Unban(steamId))
		{
			return ConsoleAnswer.Refused("That player is not banned.", "admin.answer.refused_unban");
		}

		return ConsoleAnswer.Ok("Unbanned the selected player.", "admin.answer.unbanned");
	}
}
