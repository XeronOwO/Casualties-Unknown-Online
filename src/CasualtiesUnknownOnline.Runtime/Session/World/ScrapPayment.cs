using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Scrap requests name an item and an exact machine, never the amount or the result.</summary>
internal static class ScrapPayment
{
	internal const string Material = "scrapmetal";
	internal const EntityEventKind Kind = EntityEventKind.ScrapEaterProgress;

	internal static EntityEventMsg Request(EntityPosition address, ulong item, WorldReportGeneration generation) => new()
	{
		Kind = Kind,
		ScrapItemId = item,
		Generation = WorldReportGeneration.Stamp(generation),
		Position = address.Placement is { } point
			? new NetVector2Msg(point.X, point.Y)
			: new NetVector2Msg(address.CenterX, address.CenterY),
		ExactPlacement = address.Placement is not null,
		CreationKey = address.CreationSequence == 0 ? null : new RuntimeEntityKey(address.PrefabId!, address.X, address.Y,
			address.CreatorId, address.CreationSequence).ToKeyMsg(),
	};

	internal static EntityPosition? ReadRequest(EntityEventMsg request, WorldReportGeneration? generation) =>
		WorldReportGeneration.Relate(generation, request.Generation) == WorldGenerationRelation.Current
			? ReadIntent(request) : null;

	internal static EntityPosition? ReadIntent(EntityEventMsg request) =>
		request.Kind == Kind && request.Generation is not null && request.ScrapItemId != 0 && request.Drops is { Count: 0 }
		&& request.Extra == 0 && request.ElapsedSeconds == 0f && request.ScrapAmount == 0f
		&& request.RepairKitId == 0 && request.BatteryItemId == 0 && request.BatteryRevision == 0
		? ReadAddress(request) : null;

	internal static EntityPosition? ReadAddress(EntityEventMsg row, bool allowLegacyCell = false)
	{
		if (row.Position is not { } position || !Finite(position.X) || !Finite(position.Y))
		{
			return null;
		}

		var cell = EntityPosition.FromWorld(position.X, position.Y);
		if (row.CreationKey is { } key)
		{
			return !row.ExactPlacement && !string.IsNullOrEmpty(key.Id) && key.CreatorSteamId != 0 && key.CreationSequence != 0
				&& cell.X == key.CellX && cell.Y == key.CellY
				? cell with { CreatorId = key.CreatorSteamId, CreationSequence = key.CreationSequence, PrefabId = key.Id }
				: null;
		}

		return row.ExactPlacement ? EntityPosition.FromPlacement(position.X, position.Y) : allowLegacyCell ? cell : null;
	}

	internal static bool IsExact(EntityPosition address) => address.Placement is { } point
		? Finite(point.X) && Finite(point.Y) && address == EntityPosition.FromPlacement(point.X, point.Y)
		: address.CreatorId != 0 && address.CreationSequence != 0 && !string.IsNullOrEmpty(address.PrefabId);

	// Older cuts wrote the same truncated percentage into both tables, keyed by cell only.
	internal static byte LegacyPercent(WorldEntityState? state, EntityPosition cell) =>
		state?.TrapStates.FirstOrDefault(fact => fact.Kind == (int)Kind && fact.Position == cell)?.Extra
		?? state?.Consumptions.FirstOrDefault(fact => fact.Kind == (int)Kind && fact.Position == cell)?.Extra ?? 0;

	private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
