using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// One restored cut's world-entity facts in the shape the live world takes them:
/// the flat state lists the Game Adapter's own appliers consume, and the placed
/// native structures whose authored building children the host recreates.
///
/// It is ONE value because the host writes all facts in one call, and it is a
/// RUNTIME shape because which kernel fact becomes which row — and how a
/// consumption's elapsed time is derived from the cut's timestamp — is part of
/// the projection, not of the layer that knows the game's types. The Game Adapter
/// therefore applies the state rows exactly as it applies the guest's projection,
/// while the host's main-menu saved-world load rebuilds placed structure children at the same
/// world-entry seam. The mapping stays testable without a running game.
/// </summary>
public sealed record RestoredWorldEntityFacts(
	IReadOnlyList<EntityEventMsg> Traps,
	IReadOnlyList<OpenedEntityFact> Opened,
	IReadOnlyList<BuildingEntityHealthEntryMsg> Health)
{
	/// <summary>Placed native sites whose authored BuildingEntity children must be recreated after world regeneration.</summary>
	public IReadOnlyList<PlacedNativeStructureFact> PlacedNativeStructures { get; init; } = [];

	/// <summary>A cut that carried no world-entity fact: the live-world write is a no-op, not a failure.</summary>
	public static readonly RestoredWorldEntityFacts Empty = new([], [], []);

	/// <summary>How many rows the state lists and structure placements hold together — the count the restore report names.</summary>
	public int Count => Traps.Count + Opened.Count + Health.Count + PlacedNativeStructures.Count;

	// A spike can fire and later lose its support. Once the saved layout has been installed,
	// replay only the spent states of surviving seats. The remaining history stays in the kernel.
	internal RestoredWorldEntityFacts WithRestoredSpikes(IReadOnlyList<SaveGeneratedSpikePlacement> layout)
	{
		var seats = new HashSet<EntityPosition>(layout.Where(s => s.Spent).Select(s => EntityPosition.FromWorld(s.X, s.Y)));
		return this with
		{
			Traps = [.. Traps.Where(row => row.Kind != EntityEventKind.SpikeStabbed || row.CreationKey is not null
				|| seats.Contains(EntityPosition.FromWorld(row.Position.X, row.Position.Y)))],
		};
	}
}
