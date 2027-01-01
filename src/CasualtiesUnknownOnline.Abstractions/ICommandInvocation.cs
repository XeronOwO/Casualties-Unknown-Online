using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// What a command's handler is told when it runs: the registered name, the alias the player actually typed (empty for the name itself), the arguments after
/// the command word, and the caller's own identity and session snapshot.
/// </summary>
public interface ICommandInvocation
{
	/// <summary>The registered command name.</summary>
	string Name { get; }

	/// <summary>The alias that reached the command, or <c>null</c> when the player typed the name itself.</summary>
	string? Alias { get; }

	/// <summary>
	/// Arguments after the command word, in order. Ordinary values are unquoted.
	/// Selector and player arguments retain quotes so literal names remain distinct from selectors and IDs.
	/// An explicit <see cref="CommandArgument.RemainingText"/> is verbatim.
	/// </summary>
	IReadOnlyList<string> Arguments { get; }

	/// <summary>The local SteamId of the process that runs the handler.</summary>
	ulong LocalSteamId { get; }

	/// <summary>
	/// The SteamId of the player who ASKED for this run. It equals <see cref="LocalSteamId"/> for a command this process ran for its own player, and is the
	/// member's id when the host runs a <see cref="CommandScope.HostRelayed"/> command on that member's behalf — so a handler that says "you" means the player
	/// who typed, not the machine that executed.
	/// </summary>
	ulong RequesterSteamId { get; }

	/// <summary>
	/// Resolves one player selector against the bodies present at invocation. Self and distances use
	/// the requester, including on the host. Requires <see cref="ModPermission.ReadGameState"/>.
	/// Returns no IDs for an absent requester, missing permission, invalid input or no matches.
	/// Keep the result when using random selection more than once.
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	IReadOnlyList<ulong> ResolvePlayers(string selector);

	/// <summary>Display label for a player in the same command snapshot. Requires ReadGameState.</summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	string? PlayerName(ulong steamId);

	/// <summary>
	/// Host-relayed cheat commands may defer one remote player's success until that player confirms the action.
	/// Send the supplied receipt ID with the mod instruction and return whether it was sent. Return the resulting
	/// answer to the console. A queued result is silent until confirmation, departure or timeout.
	/// </summary>
	[ApiStability(ApiStabilityLevel.Experimental)]
	ConsoleAnswer AwaitPlayer(ulong steamId, ConsoleAnswer success, Func<ulong, bool> send);

	/// <summary>The session state at execution time.</summary>
	ISessionInfo Session { get; }
}
