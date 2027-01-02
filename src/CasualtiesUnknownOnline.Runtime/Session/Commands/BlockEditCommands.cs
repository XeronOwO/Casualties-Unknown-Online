using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

internal sealed class BlockEditCommands(
	ISessionControl session,
	IEntitySyncControl entities,
	IWorldControl world,
	ILogger<BlockEditCommands> log,
	IWorldCommandView? view = null,
	ICommandBlockAccess? blocks = null) : IHostConsoleGroup
{
	private static readonly CommandArgument X = CommandArgument.Value("x", CommandArgumentKind.Number);
	private static readonly CommandArgument Y = CommandArgument.Value("y", CommandArgumentKind.Number);
	private static readonly CommandArgument Tile = CommandArgument.Value("tile", CommandArgumentKind.ResourceLocation);
	private static IReadOnlyList<CommandSyntax> SetSyntax { get; } = [new(X, Y, Tile, CommandArgument.Choice("mode", "replace", "keep").Optional())];
	private static IReadOnlyList<CommandSyntax> FillSyntax { get; } = [new(X, Y, X, Y, Tile, CommandArgument.Choice("mode", "replace", "keep", "outline", "hollow").Optional())];
	private static IReadOnlyList<CommandSyntax> CloneSyntax { get; } = [new(X, Y, X, Y, X, Y, CommandArgument.Choice("mode", "replace", "masked").Optional())];

	[ConsoleCommand("setblock", "Replace one foreground block.", CommandPermission.Cheat,
		"/setblock <x> <y> <block> [replace|keep]", Syntax = nameof(SetSyntax))]
	private ConsoleAnswer Set(IReadOnlyList<string> args) => AnswerOnHost("setblock", session.LocalSteamId, args);

	[ConsoleCommand("setblockbg", "Replace one background tile.", CommandPermission.Cheat,
		"/setblockbg <x> <y> <block> [replace|keep]", Syntax = nameof(SetSyntax))]
	private ConsoleAnswer SetBackground(IReadOnlyList<string> args) => AnswerOnHost("setblockbg", session.LocalSteamId, args);

	[ConsoleCommand("fill", "Fill a foreground rectangle, including both corners.", CommandPermission.Cheat,
		"/fill <x1> <y1> <x2> <y2> <block> [replace|keep|outline|hollow]", Syntax = nameof(FillSyntax))]
	private ConsoleAnswer Fill(IReadOnlyList<string> args) => AnswerOnHost("fill", session.LocalSteamId, args);

	[ConsoleCommand("fillbg", "Fill a background rectangle, including both corners.", CommandPermission.Cheat,
		"/fillbg <x1> <y1> <x2> <y2> <block> [replace|keep|outline|hollow]", Syntax = nameof(FillSyntax))]
	private ConsoleAnswer FillBackground(IReadOnlyList<string> args) => AnswerOnHost("fillbg", session.LocalSteamId, args);

	[ConsoleCommand("clone", "Copy a foreground rectangle to a lower-left anchor.", CommandPermission.Cheat,
		"/clone <x1> <y1> <x2> <y2> <x> <y> [replace|masked]", Syntax = nameof(CloneSyntax))]
	private ConsoleAnswer Clone(IReadOnlyList<string> args) => AnswerOnHost("clone", session.LocalSteamId, args);

	[ConsoleCommand("clonebg", "Copy a background rectangle to a lower-left anchor.", CommandPermission.Cheat,
		"/clonebg <x1> <y1> <x2> <y2> <x> <y> [replace|masked]", Syntax = nameof(CloneSyntax))]
	private ConsoleAnswer CloneBackground(IReadOnlyList<string> args) => AnswerOnHost("clonebg", session.LocalSteamId, args);

	public ConsoleAnswer AnswerOnHost(string command, ulong requester, IReadOnlyList<string> args)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || !session.LocalInWorld
			|| world.CurrentGeneration is not { } generation || view is null || blocks is null
			|| !view.TryRead(out var grid, out var local, out _) || view.BiomeDepth != world.Decisions.Run?.BiomeDepth
			|| (requester != session.LocalSteamId && (!session.TryGetMember(requester, out var member)
				|| !member.Handshaken || !member.InWorld)))
		{
			return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
		}

		var players = CommandPlayerTargets.Read(session, entities, requester);
		if (players.Count == 0)
		{
			return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
		}

		ushort tile = 0;
		var origin = requester == session.LocalSteamId ? local : players[0].Position;
		var pairs = BlockEditPlan.CoordinatePairs(command);
		var tileIndex = 2 * pairs + 1;
		if (pairs < 3 && (args.Count <= tileIndex || !Resolve(args[tileIndex], blocks, out tile)))
		{
			var name = args.Count > tileIndex ? args[tileIndex] : string.Empty;
			return ConsoleAnswer.Refused($"Unknown block {name}. Use a namespaced tile id.", "edit.tile", name);
		}

		if (!BlockEditPlan.TryCreate(command, args, origin, grid, blocks, tile, out var changes, out var tooLarge))
		{
			return tooLarge ? ConsoleAnswer.Refused($"Edit at most {BlockEditPlan.MaxCells} cells at once.", "edit.size",
				BlockEditPlan.MaxCells.ToString(CultureInfo.InvariantCulture))
				: ConsoleAnswer.Refused("Use coordinates inside the current layer.", "edit.bounds");
		}

		if (!world.CanEditBlocks(changes))
		{
			return ConsoleAnswer.Refused("The layer has no room for this many changed cells.", "edit.capacity");
		}

		var applied = new List<DamagedBlock>(changes.Count);
		try
		{
			foreach (var change in changes)
			{
				blocks.Write(change);
				applied.Add(change);
			}
		}
		finally
		{
			world.PublishBlockEdit(applied);
			log.LogInformation("[WorldEdit] {Requester} ran /{Command} in layer {Layer}: {Changed}/{Planned} changed.",
				requester, command, generation.LayerIndex, applied.Count, changes.Count);
		}

		return ConsoleAnswer.Ok($"Changed {applied.Count} cells with /{command}.", "edit.changed",
			command, applied.Count.ToString(CultureInfo.InvariantCulture));
	}

	private static bool Resolve(string input, ICommandBlockAccess source, out ushort tile)
	{
		tile = 0;
		if (!ContentId.TryParse(input, out var id))
		{
			if (!ContentId.TryCreate(ContentId.BuiltInNamespace, input, out id))
			{
				return false;
			}
		}

		return source.TryResolve(id, out tile);
	}
}
