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
	CommandReceipts receipts,
	ILocalTravel? travel = null,
	IWorldCommandView? view = null) : IHostConsoleGroup
{
	private const string TpUsage = "/tp [targets] <player | cursor | x y>";
	private static readonly CommandArgument Player = CommandArgument.Value("player", CommandArgumentKind.Selector);
	private static readonly CommandArgument X = CommandArgument.Value("x", CommandArgumentKind.Number);
	private static readonly CommandArgument Y = CommandArgument.Value("y", CommandArgumentKind.Number);
	private static readonly CommandArgument TravelTarget = CommandArgument.Value("target", CommandArgumentKind.Selector);
	private static readonly CommandArgument NoClipState = CommandArgument.Choice("state", "on", "off");
	private static readonly CommandArgument ChipState = CommandArgument.Choice("state", "true", "false");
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
		new(ChipState, TravelTarget.Optional()),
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

	[ConsoleCommand("unchipped", "Remove the chip (true) or restore it (false). Defaults to yourself.", CommandPermission.Cheat,
		"/unchipped <true|false> [target]", Syntax = nameof(ChipSyntax))]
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
				case 2 when TryNoClipState(args[1], out var state):
					enabled = state;
					break;
				case 2:
					selector = args[1];
					enabled = null;
					break;
				case 3:
					selector = args[1];
					if (!TryNoClipState(args[2], out var requested))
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
			if (args.Count is < 2 or > 3 || !bool.TryParse(args[1], out var state))
			{
				return ConsoleAnswer.Refused("Use true to remove the chip or false to restore it, then optionally specify a target.", "travel.chip.invalid");
			}
			enabled = state;
			if (args.Count == 3)
			{
				selector = args[2];
			}
		}

		var players = CommandPlayerTargets.Read(session, entities, requester);
		if (ResolveMany(selector, players, out var targets) is { } refusal)
		{
			return refusal;
		}

		var action = command == "noclip" ? TravelAction.NoClip : TravelAction.Unchipped;
		var count = targets.Count.ToString(CultureInfo.InvariantCulture);
		var result = targets.Count == 1
			? ConsoleAnswer.Ok($"Applied /{command}.", "native.applied", command, targets[0].SteamId.ToString(CultureInfo.InvariantCulture))
			: ConsoleAnswer.Ok($"Applied /{command} to {count} players.", "travel.group_issued", command, count);
		if (action == TravelAction.Unchipped)
		{
			if (targets.Count == 1 && targets[0].IsExecutor)
			{
				result = enabled == true
					? ConsoleAnswer.Ok("Removed own chip.", "travel.chip.remove_self")
					: ConsoleAnswer.Ok("Restored own chip.", "travel.chip.restore_self");
			}
			else
			{
				result = enabled == true
					? ConsoleAnswer.Ok($"Removed chips from {count} players.", "travel.chip.remove", count)
					: ConsoleAnswer.Ok($"Restored chips for {count} players.", "travel.chip.restore", count);
			}
		}

		return receipts.Run(requester, command, generation, targets.Select(target => target.SteamId), result,
			(target, id) => Apply(target, new TravelInstructionMsg
			{
				Generation = generation,
				Action = action,
				Enabled = enabled,
				ReceiptId = id,
			}));
	}

	private static bool TryNoClipState(string value, out bool enabled)
	{
		if (value.Equals("on", StringComparison.OrdinalIgnoreCase))
		{
			enabled = true;
			return true;
		}

		if (value.Equals("off", StringComparison.OrdinalIgnoreCase))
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

		WorldCoordinates grid = default;
		if (view is not null && !view.TryRead(out grid, out _, out _))
		{
			return Unavailable();
		}

		var moves = new Dictionary<ulong, NetVector2>(sources.Count);
		foreach (var source in sources)
		{
			NetVector2 destination;
			if (coordinateDestination)
			{
				var xToken = selfCoordinates ? args[1] : args[args.Count - 2];
				var yToken = selfCoordinates ? args[2] : args[args.Count - 1];
				if (!WorldCoordinates.TryAxis(xToken, source.Position.X, out var x) || !WorldCoordinates.TryAxis(yToken, source.Position.Y, out var y))
				{
					return ConsoleAnswer.Refused("Use finite coordinates or offsets such as ~2 ~.", "travel.invalid_position");
				}

				destination = new NetVector2(x, y);
			}
			else
			{
				destination = destinationPlayer.Position;
			}

			if (view is not null && !grid.TryCell(destination, out _))
			{
				return ConsoleAnswer.Refused("Position outside this layer.", "travel.outside");
			}

			moves.Add(source.SteamId, destination);
		}

		return receipts.Run(requester, "tp", generation, moves.Keys,
			ConsoleAnswer.Ok($"Teleported {moves.Count} selected player(s).", "travel.group", moves.Count.ToString(CultureInfo.InvariantCulture)),
			(target, id) => Apply(target, new TravelInstructionMsg
			{
				Generation = generation,
				Action = TravelAction.Teleport,
				Position = moves[target].ToNetVector2Msg(),
				ReceiptId = id,
			}));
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

	private static bool IsCoordinate(string token) => WorldCoordinates.TryAxis(token, 0, out _);

	private bool Apply(ulong target, TravelInstructionMsg msg) =>
		msg.IsValid && (target == session.LocalSteamId ? travel?.Apply(msg) == true : sender.TrySend(target, NetMsg.TravelInstruction, msg));

	private static ConsoleAnswer Unavailable() => ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");

	private static ConsoleAnswer InvalidLayer() => ConsoleAnswer.Refused("The layer is unavailable or a transition is already running.", "travel.invalid_layer");

	private static ConsoleAnswer InvalidTravelState() => ConsoleAnswer.Refused("Use on or off for this player state.", "travel.invalid_state");
}
