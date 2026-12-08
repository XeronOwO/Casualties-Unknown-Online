using System.Linq;
using CasualtiesUnknownOnline.GameState.Kernel;

namespace CasualtiesUnknownOnline.GameState.Domains.Items;

internal static class FleshRebuilderLoadRules
{
	internal static DomainDecision Decide(SpendFleshRebuilderLoadCommand command, KernelReadModel state)
	{
		if (command.Actor.Value == 0
			|| state.FindItem(command.Tool.AggregateId) is not { } tool
			|| tool.Identity.DefinitionId != SpendFleshRebuilderLoadCommand.ToolDefinition
			|| !(tool.Data.Condition > 0f)
			|| ItemLocationChain.HolderOf(tool, state.FindItem) != command.Actor.Value)
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, "the offered flesh rebuilder is no longer carried by the operator");
		}

		if (tool.Revision != command.Tool.Revision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision, "the offered flesh rebuilder changed");
		}

		var expected = command.Ingredients.OrderBy(row => row.AggregateId).ToArray();
		if (expected.Length < SpendFleshRebuilderLoadCommand.MinimumIngredients)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "a flesh rebuilder needs at least three ingredients");
		}

		var contents = state.Items.Values
			.Where(item => item.Location.Kind == ItemLocationKind.Contained && item.Location.ParentItemId == tool.Identity.InstanceId)
			.OrderBy(item => item.Identity.InstanceId).ToArray();
		if (contents.Length != expected.Length)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "the full flesh rebuilder load differs from the offer");
		}

		for (var i = 0; i < contents.Length; i++)
		{
			var child = contents[i];
			if (child.Identity.InstanceId != expected[i].AggregateId
				|| child.Identity.DefinitionId != SpendFleshRebuilderLoadCommand.IngredientDefinition
				|| !(child.Data.Condition > 0f))
			{
				return DomainDecision.Reject(RejectionReason.Conflict, "the offered load no longer matches the usable stock ingredients");
			}

			if (child.Revision != expected[i].Revision)
			{
				return DomainDecision.Reject(RejectionReason.WrongRevision, "a flesh rebuilder ingredient changed");
			}
		}

		// A stock ingredient is a leaf. Never spend an unnamed child or turn a container's contents into dangling rows.
		var ingredientIds = contents.Select(child => child.Identity.InstanceId).ToHashSet();
		if (state.Items.Values.Any(item => item.Location.Kind == ItemLocationKind.Contained && ingredientIds.Contains(item.Location.ParentItemId)))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "a flesh rebuilder ingredient is not a leaf item");
		}

		return DomainDecision.Accept([.. contents.Select(child => new ItemDestroyedEvent(
			child.Identity, child.Revision + 1, ItemLocation.Terminal(), TerminalKind.Consumed))]);
	}
}
