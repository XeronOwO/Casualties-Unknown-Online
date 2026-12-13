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
		? EntityEventProfiles.ReadExactAddress(request) : null;
}
