using CasualtiesUnknownOnline.GameState.Kernel;

namespace CasualtiesUnknownOnline.GameState.Domains.Items;

/// <summary>State changes keep the item's instance and location, including a native replacement in the owner's hand.</summary>
internal static class ItemStateUpdateRules
{
	internal static DomainDecision Decide(UpdateItemStateCommand command, KernelReadModel state)
	{
		if (state.FindItem(command.InstanceId) is not { } item)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"item {command.InstanceId} does not exist");
		}

		if (item.Location.Kind == ItemLocationKind.Terminal)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal item {command.InstanceId} cannot update payload");
		}

		if (item.Revision != command.ExpectedRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"item {command.InstanceId} revision {item.Revision} does not match expected {command.ExpectedRevision}");
		}

		var identity = item.Identity;
		if (command.ReplacementDefinition is { } replacement)
		{
			if (command.Authority != AuthorityKind.HostOnly || string.IsNullOrWhiteSpace(replacement)
				|| ItemLocationChain.CarriedRootOf(item, state.FindItem) is null)
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition, "only a host-settled carried item can change definition");
			}
			identity = identity with { DefinitionId = replacement };
		}
		// A use digest can omit the slot. Leaving the inventory is a location transition.
		var next = command.NewData;
		if (next.SlotIndex == -1 && item.Location.Kind is ItemLocationKind.Carried or ItemLocationKind.Contained)
		{
			next = next with { SlotIndex = item.Data.SlotIndex };
		}
		return DomainDecision.Accept(new ItemDataUpdatedEvent(identity, item.Revision, item.Revision + 1, item.Data, next));
	}
}
