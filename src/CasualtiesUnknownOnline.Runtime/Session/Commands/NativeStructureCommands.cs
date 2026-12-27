using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

internal sealed class NativeStructureCommands(
	ISessionControl session,
	IEntitySyncControl entities,
	IWorldControl world,
	ItemKernelAuthority kernelAuthority,
	INativeStructurePlacement structures,
	IWorldCommandView? view = null) : IHostConsoleGroup
{
	private static IReadOnlyList<CommandSyntax> PlaceSyntax { get; } =
	[
		new(
			CommandArgument.Literal("structure"),
			CommandArgument.Value("structure"),
			CommandArgument.Value("position").Optional()),
	];

	private readonly ISessionControl _session = session;
	private readonly IEntitySyncControl _entities = entities;
	private readonly IWorldControl _world = world;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private readonly INativeStructurePlacement _structures = structures;
	private readonly IWorldCommandView? _view = view;

	[ConsoleCommand(
		"place",
		"Place a complete reusable native structure in the current layer.",
		CommandPermission.Cheat,
		"/place structure <id> [x,y]",
		Syntax = nameof(PlaceSyntax),
		Gate = ConsoleCommandGate.Cheat)]
	private ConsoleAnswer Place(IReadOnlyList<string> args) => AnswerOnHost("place", _session.LocalSteamId, args);

	public ConsoleAnswer AnswerOnHost(string command, ulong requester, IReadOnlyList<string> args)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || !_session.LocalInWorld
			|| _world.CurrentGeneration is not { }
			|| (requester != _session.LocalSteamId && (!_session.TryGetMember(requester, out var member)
				|| !member.Handshaken || !member.InWorld)))
		{
			return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
		}

		if (args.Count is < 3 or > 4 || !args[1].Equals("structure", StringComparison.OrdinalIgnoreCase))
		{
			return ConsoleAnswer.Refused("Usage: /place structure <id> [x,y]", "console.hint.usage", "/place structure <id> [x,y]");
		}

		var players = CommandPlayerTargets.Read(_session, _entities, requester);
		if (players.Count == 0)
		{
			return ConsoleAnswer.Refused("This player or world is not ready.", "travel.unavailable");
		}

		if (!TryPosition(args.Count == 4 ? args[3] : string.Empty, players[0].Position, out var x, out var y))
		{
			return ConsoleAnswer.Refused("Choose a point inside the current layer.", "travel.cursor_unavailable");
		}

		if (!_structures.TryResolveStructureId(args[2], out var structureId))
		{
			return Refusal($"Could not place structure '{args[2]}' ({NativeStructurePlacementFailure.UnknownStructure}).",
				NativeStructurePlacementFailure.UnknownStructure, args[2]);
		}

		var structureFact = new PlacedNativeStructureFact(structureId, x, y, _session.LocalSteamId);
		if (!(_kernelAuthority.QueryWorldEntities() ?? WorldEntityState.Empty).CanRecordNativeStructure(structureFact))
		{
			return Refusal($"Could not place structure '{structureId}' ({NativeStructurePlacementFailure.StateCapacity}).",
				NativeStructurePlacementFailure.StateCapacity, structureId);
		}

		if (!_structures.TryPlace(structureId, x, y, out var failure))
		{
			return Refusal($"Could not place structure '{structureId}' ({failure}).", failure, structureId);
		}

		if (!_kernelAuthority.TryRecordPlacedNativeStructure(_session.LocalSteamId, structureId, x, y, out _, out _))
		{
			return Refusal($"Placed structure '{structureId}', but could not record it for Continue.",
				NativeStructurePlacementFailure.PlacementFailed, structureId);
		}

		return ConsoleAnswer.Ok(
			$"Placed structure '{args[2]}' at ({x},{y}).",
			"place.answer.placed",
			structureId,
			x.ToString(CultureInfo.InvariantCulture),
			y.ToString(CultureInfo.InvariantCulture));
	}

	private bool TryPosition(string token, NetVector2 requesterPosition, out int x, out int y)
	{
		x = 0;
		y = 0;
		if (_view is null || !_view.TryRead(out var grid, out _, out _)
			|| _world.CurrentGeneration is not { } generation || _view.LayerIndex != generation.LayerIndex)
		{
			return false;
		}

		var point = requesterPosition;
		if (token.Length > 0 && !token.Equals("player", StringComparison.OrdinalIgnoreCase))
		{
			var values = token.Split(',');
			if (values.Length != 2
				|| !float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedX)
				|| !float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedY)
				|| !float.IsFinite(parsedX) || !float.IsFinite(parsedY))
			{
				return false;
			}

			point = new NetVector2(parsedX, parsedY);
		}

		if (!grid.TryCell(point, out var cell))
		{
			return false;
		}

		x = cell.X;
		y = cell.Y;
		return true;
	}

	private static ConsoleAnswer Refusal(string sentence, NativeStructurePlacementFailure failure, string id) => failure switch
	{
		NativeStructurePlacementFailure.UnknownStructure => ConsoleAnswer.Refused(sentence, "place.answer.refused.unknown_structure", id),
		NativeStructurePlacementFailure.WorldUnavailable => ConsoleAnswer.Refused(sentence, "place.answer.refused.world_unavailable", id),
		NativeStructurePlacementFailure.MissingNativeMap => ConsoleAnswer.Refused(sentence, "place.answer.refused.missing_native_map", id),
		NativeStructurePlacementFailure.UnsupportedTransform => ConsoleAnswer.Refused(sentence, "place.answer.refused.unsupported_transform", id),
		NativeStructurePlacementFailure.EmptyStructure => ConsoleAnswer.Refused(sentence, "place.answer.refused.empty_structure", id),
		NativeStructurePlacementFailure.OutsideLayer => ConsoleAnswer.Refused(sentence, "place.answer.refused.outside_layer", id),
		NativeStructurePlacementFailure.UnsupportedTile => ConsoleAnswer.Refused(sentence, "place.answer.refused.unsupported_tile", id),
		NativeStructurePlacementFailure.Occupied => ConsoleAnswer.Refused(sentence, "place.answer.refused.occupied", id),
		NativeStructurePlacementFailure.StateCapacity => ConsoleAnswer.Refused(sentence, "place.answer.refused.state_capacity", id),
		NativeStructurePlacementFailure.PlacementFailed => ConsoleAnswer.Refused(sentence, "place.answer.refused.placement_failed", id),
		NativeStructurePlacementFailure.RollbackFailed => ConsoleAnswer.Refused(sentence, "place.answer.refused.rollback_failed", id),
		_ => ConsoleAnswer.Refused(sentence, "place.answer.refused.placement_failed", id),
	};
}
