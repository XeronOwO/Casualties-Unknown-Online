using System;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Protocol.Wire;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>The initial motion travels with the relocation so the receiving host can simulate the throw.</summary>
internal static class ItemDropWireMapper
{
	internal static WireEvent ToWireEvent(ItemRelocatedEvent relocated) =>
		new()
		{
			Kind = WireEventKind.ItemRelocated,
			Identity = KernelWireMapper.ToWireIdentity(relocated.Identity),
			OldRevision = relocated.OldRevision,
			NewRevision = relocated.NewRevision,
			OldLocation = KernelWireMapper.ToWireLocation(relocated.OldLocation),
			NewLocation = KernelWireMapper.ToWireLocation(relocated.NewLocation),
			NewData = relocated.NewData is null ? null : KernelWireMapper.ToWireData(relocated.NewData.Value),
			VelocityX = relocated.VelocityX,
			VelocityY = relocated.VelocityY,
			Rotation = relocated.Rotation,
			AngularVelocity = relocated.AngularVelocity,
		};

	internal static ItemRelocatedEvent FromWireEvent(WireEvent @event) =>
		new(
			KernelWireMapper.FromWireIdentity(@event.Identity),
			@event.OldRevision,
			@event.NewRevision,
			KernelWireMapper.FromWireLocation(@event.OldLocation ?? new WireItemLocation { Kind = WireItemLocationKind.Terminal }),
			KernelWireMapper.FromWireLocation(@event.NewLocation ?? new WireItemLocation { Kind = WireItemLocationKind.Terminal }),
			@event.NewData is null ? null : KernelWireMapper.FromWireData(@event.NewData),
			@event.VelocityX,
			@event.VelocityY,
			@event.Rotation,
			@event.AngularVelocity);

	internal static DropItemCommand FromWireCommand(WireCommand command, OperationId operation, ActorId actor,
		RunEpoch epoch, AuthorityKind authority, ItemIdentity identity) =>
		new(
			operation,
			actor,
			epoch,
			authority,
			identity.InstanceId,
			KernelWireMapper.FromWireLocation(command.Location ?? throw new InvalidOperationException("drop command lacks location")),
			command.ExpectedRevision,
			command.Data is null ? null : KernelWireMapper.FromWireData(command.Data),
			command.VelocityX,
			command.VelocityY,
			command.Rotation,
			command.AngularVelocity);
}
