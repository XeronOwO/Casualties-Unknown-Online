using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

internal sealed class TravelCommands(
	ISessionControl session,
	IEntitySyncControl entities,
	IWorldControl world,
	PacketSender sender,
	ILocalTravel? travel = null) : IHostConsoleGroup
{
	private const string TpUsage = "/tp <destination> | /tp <x> <y> | /tp <selector> <destination> | /tp <selector> <x> <y>";
	private static readonly CommandArgument Player = CommandArgument.Value("player", CommandArgumentKind.Selector);
	private static readonly CommandArgument X = CommandArgument.Value("x", CommandArgumentKind.Number);
	private static readonly CommandArgument Y = CommandArgument.Value("y", CommandArgumentKind.Number);
	private static readonly CommandArgument TravelTarget = CommandArgument.Value("target", CommandArgumentKind.Selector);
	private static readonly CommandArgument NoClipState = CommandArgument.Choice("state", "on", "off");
	private static readonly CommandArgument ChipState = CommandArgument.Choice("state", "on", "off", "true", "false");
	private static IReadOnlyList<CommandSyntax> TeleportSyntax { get; } =
	[
		new(Player),
		new(X, Y),
		new(Player, Player),
		new(Player, X, Y),
	];

	private static IReadOnlyList<CommandSyntax> NoClipSyntax { get; } =
	[
		new(NoClipState.Optional()),
		new(TravelTarget),
		new(TravelTarget, NoClipState.Optional()),
	];
	private static IReadOnlyList<CommandSyntax> ChipSyntax { get; } =
	[
		new(ChipState),
		new(TravelTarget, ChipState),
	];
	private static IReadOnlyList<CommandSyntax> LayerSyntax { get; } =
		[new(CommandArgument.Value("layer", CommandArgumentKind.Number).Optional())];

	[ConsoleCommand("tp", "Teleport to a player, or move a player to another player or coordinates.", CommandPermission.Cheat,
		TpUsage, Aliases = new[] { "teleport" }, Syntax = nameof(TeleportSyntax))]
	private ConsoleAnswer Teleport(IReadOnlyList<string> args) => AnswerOnHost("tp", session.LocalSteamId, args);

	[ConsoleCommand("noclip", "Toggle collision-free flight for yourself or set it for selected players.", CommandPermission.Cheat,
		"/noclip [on|off] | /noclip <selector> [on|off]",
		Aliases = new[] { "clip" }, Syntax = nameof(NoClipSyntax))]
	private ConsoleAnswer NoClip(IReadOnlyList<string> args) => AnswerOnHost("noclip", session.LocalSteamId, args);

	[ConsoleCommand("unchipped", "Set chipless mode for yourself or selected players.", CommandPermission.Cheat,
		"/unchipped on|off|true|false | /unchipped <selector> on|off|true|false", Syntax = nameof(ChipSyntax))]
	private ConsoleAnswer Unchipped(IReadOnlyList<string> args) => AnswerOnHost("unchipped", session.LocalSteamId, args);

	[ConsoleCommand("skiplayer", "Advance everyone to the next layer or a specific layer.", CommandPermission.Cheat, "/skiplayer [layer]",
		Aliases = new[] { "skilayer" }, Syntax = nameof(LayerSyntax))]
	private ConsoleAnswer Advance(IReadOnlyList<string> args) => AnswerOnHost("skiplayer", session.LocalSteamId, args);

	public ConsoleAnswer AnswerOnHost(string command, ulong requester, IReadOnlyList<string> args)
	{
		if (!session.SessionActive || session.Role != SessionRole.Host || !session.LocalInWorld
			|| world.CurrentGeneration is not { } generation
			|| (requester != session.LocalSteamId && (!session.TryGetMember(requester, out var member) || !member.Handshaken || !member.InWorld)))
		{
			return Unavailable();
		}

		if (command == "skiplayer")
		{
			int? requested = null;
			if (args.Count == 2)
			{
				if (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var layer) || layer > byte.MaxValue)
				{
					return InvalidLayer();
				}

				requested = layer;
			}

			return travel is not null && travel.TryAdvance(requested, out var target)
				? ConsoleAnswer.Ok($"Advancing to layer {target + 1} (index {target}).", "travel.layer",
					(target + 1).ToString(CultureInfo.InvariantCulture), target.ToString(CultureInfo.InvariantCulture))
				: InvalidLayer();
		}

		if (command == "tp")
		{
			return Move(requester, args, generation);
		}

		if (command is not ("noclip" or "unchipped"))
		{
			return Unavailable();
		}

		return ChangePlayerState(command, requester, args, generation);
	}

	private ConsoleAnswer ChangePlayerState(string command, ulong requester, IReadOnlyList<string> args, WorldGenerationMsg generation)
	{
		var selector = "@s";
		bool? enabled;
		if (command == "noclip")
		{
			switch (args.Count)
			{
				case 1:
					enabled = null;
					break;
				case 2 when TryTravelState(args[1], allowBooleanWords: false, out var state):
					enabled = state;
					break;
				case 2:
					selector = args[1];
					enabled = null;
					break;
				case 3:
					selector = args[1];
					if (!TryTravelState(args[2], allowBooleanWords: false, out var requested))
					{
						return InvalidTravelState();
					}

					enabled = requested;
					break;
				default:
					return InvalidTravelState();
			}
		}
		else
		{
			if (args.Count == 2 && TryTravelState(args[1], allowBooleanWords: true, out var state))
			{
				enabled = state;
			}
			else if (args.Count == 3 && TryTravelState(args[2], allowBooleanWords: true, out state))
			{
				selector = args[1];
				enabled = state;
			}
			else
			{
				return InvalidTravelState();
			}
		}

		var players = CommandPlayerTargets.Read(session, entities, requester);
		if (ResolveMany(selector, players, out var targets) is { } refusal)
		{
			return refusal;
		}

		var action = command == "noclip" ? TravelAction.NoClip : TravelAction.Unchipped;
		var successes = 0;
		ConsoleAnswer? singleResult = null;
		foreach (var target in targets)
		{
			var result = Apply(target.SteamId, new TravelInstructionMsg
			{
				Generation = generation,
				Action = action,
				Enabled = enabled,
			}, command);
			if (targets.Count == 1)
			{
				singleResult = result;
			}

			if (result.Kind == ConsoleAnswerKind.Success)
			{
				successes++;
			}
		}

		if (targets.Count == 1)
		{
			return singleResult ?? Unavailable();
		}

		return successes == targets.Count
			? ConsoleAnswer.Ok($"Issued /{command} for {successes} selected player(s).", "travel.group_issued",
				command, successes.ToString(CultureInfo.InvariantCulture))
			: ConsoleAnswer.Refused($"Issued /{command} for {successes} of {targets.Count} selected player(s).", "travel.group_partial",
				command, successes.ToString(CultureInfo.InvariantCulture), targets.Count.ToString(CultureInfo.InvariantCulture));
	}

	private static bool TryTravelState(string value, bool allowBooleanWords, out bool enabled)
	{
		if (value.Equals("on", StringComparison.OrdinalIgnoreCase) || (allowBooleanWords && value.Equals("true", StringComparison.OrdinalIgnoreCase)))
		{
			enabled = true;
			return true;
		}

		if (value.Equals("off", StringComparison.OrdinalIgnoreCase) || (allowBooleanWords && value.Equals("false", StringComparison.OrdinalIgnoreCase)))
		{
			enabled = false;
			return true;
		}

		enabled = false;
		return false;
	}

	private ConsoleAnswer Move(ulong requester, IReadOnlyList<string> args, WorldGenerationMsg generation)
	{
		var players = CommandPlayerTargets.Read(session, entities, requester);
		if (args.Count is < 2 or > 4 || players.Count == 0)
		{
			return Unavailable();
		}

		var selfCoordinates = args.Count == 3 && IsCoordinate(args[1]) && IsCoordinate(args[2]);
		var coordinateDestination = selfCoordinates || args.Count == 4;
		var sourceToken = args.Count == 2 || selfCoordinates ? "@s" : args[1];
		if (ResolveMany(sourceToken, players, out var sources) is { } refusal)
		{
			return refusal;
		}

		CommandSelectorResolver.Target destinationPlayer = default;
		if (!coordinateDestination && ResolveOne(args[args.Count == 2 ? 1 : 2], players, out destinationPlayer) is { } targetRefusal)
		{
			return targetRefusal;
		}

		var successes = 0;
		foreach (var source in sources)
		{
			NetVector2 destination;
			if (coordinateDestination)
			{
				var xToken = selfCoordinates ? args[1] : args[args.Count - 2];
				var yToken = selfCoordinates ? args[2] : args[args.Count - 1];
				if (!Coordinate(xToken, source.Position.X, out var x) || !Coordinate(yToken, source.Position.Y, out var y))
				{
					return ConsoleAnswer.Refused("Use finite coordinates or offsets such as ~2 ~.", "travel.invalid_position");
				}

				destination = new NetVector2(x, y);
			}
			else
			{
				destination = destinationPlayer.Position;
			}

			var result = Apply(source.SteamId, new TravelInstructionMsg
			{
				Generation = generation,
				Action = TravelAction.Teleport,
				Position = destination.ToNetVector2Msg(),
			}, "tp");
			if (result.Kind == ConsoleAnswerKind.Success)
			{
				successes++;
			}
		}

		return successes == sources.Count
			? ConsoleAnswer.Ok($"Teleported {successes} selected player(s).", "travel.group", successes.ToString(CultureInfo.InvariantCulture))
			: ConsoleAnswer.Refused($"Teleport reached {successes} of {sources.Count} selected player(s).", "travel.partial",
				successes.ToString(CultureInfo.InvariantCulture), sources.Count.ToString(CultureInfo.InvariantCulture));
	}

	private static ConsoleAnswer? ResolveMany(string input, IReadOnlyList<CommandSelectorResolver.Target> players,
		out IReadOnlyList<CommandSelectorResolver.Target> results)
	{
		var matches = CommandSelectorResolver.Resolve(input, players, out var ambiguous);
		if (ambiguous)
		{
			results = [];
			return CommandMemberTargets.Ambiguous();
		}

		if (matches.Count == 0)
		{
			results = [];
			return ConsoleAnswer.Refused($"No player matches {input}.", "selector.answer.no_match", input);
		}

		var selected = new HashSet<ulong>(matches);
		results = [.. players.Where(player => selected.Contains(player.SteamId))];
		return null;
	}

	private static ConsoleAnswer? ResolveOne(string input, IReadOnlyList<CommandSelectorResolver.Target> players,
		out CommandSelectorResolver.Target result)
	{
		result = default;
		var matches = CommandSelectorResolver.Resolve(input, players, out var ambiguous);
		if (ambiguous)
		{
			return CommandMemberTargets.Ambiguous();
		}

		if (matches.Count != 1)
		{
			return matches.Count == 0 ? ConsoleAnswer.Refused($"No player matches {input}.", "selector.answer.no_match", input)
				: ConsoleAnswer.Refused("Select exactly one player.", "travel.one_player");
		}

		result = players.First(p => p.SteamId == matches[0]);
		return null;
	}

	private static bool Coordinate(string token, float origin, out float coordinate)
	{
		var relative = token.StartsWith("~", StringComparison.Ordinal);
		coordinate = origin;
		if (token == "~")
		{
			return float.IsFinite(coordinate);
		}

		if (!float.TryParse(relative ? token.Substring(1) : token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
		{
			return false;
		}

		coordinate = relative ? origin + value : value;
		return float.IsFinite(coordinate);
	}

	private static bool IsCoordinate(string token) => Coordinate(token, 0, out _);

	private ConsoleAnswer Apply(ulong target, TravelInstructionMsg msg, string verb)
	{
		if (!msg.IsValid)
		{
			return Unavailable();
		}

		if (target == session.LocalSteamId)
		{
			return travel?.Apply(msg) == true ? ConsoleAnswer.Ok($"Applied /{verb}.", "travel.applied", verb) : Unavailable();
		}

		return sender.TrySend(target, NetMsg.TravelInstruction, msg) ? ConsoleAnswer.Ok($"Sent /{verb} to the player.", "travel.sent", verb) : Unavailable();
	}

	private static ConsoleAnswer Unavailable() => ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");

	private static ConsoleAnswer InvalidLayer() => ConsoleAnswer.Refused("The layer is unavailable or a transition is already running.", "travel.invalid_layer");

	private static ConsoleAnswer InvalidTravelState() => ConsoleAnswer.Refused("Use on or off for this player state.", "travel.invalid_state");
}
