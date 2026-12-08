using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.GameState.Domains.Items;

/// <summary>Spend the exact stock load that was offered to the patient's operation, not a later refill.</summary>
public sealed record SpendFleshRebuilderLoadCommand(
	OperationId OperationId,
	ActorId Actor,
	RunEpoch RunEpoch,
	ExpectedRevision Tool,
	IReadOnlyList<ExpectedRevision> Ingredients) : GameCommand(
		OperationId, Actor, RunEpoch, AuthorityKind.HostOnly, [Tool, .. Ingredients.OrderBy(item => item.AggregateId)])
{
	public const string ToolDefinition = "minifleshrebuilder";
	public const string IngredientDefinition = "experimentflesh";
	public const int MinimumIngredients = 3;
}
