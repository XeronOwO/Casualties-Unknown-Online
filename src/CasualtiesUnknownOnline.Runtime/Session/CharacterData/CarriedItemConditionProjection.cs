using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>The carrier measures wear and equipment power. The host verifies each observed row and its placement.</summary>
internal sealed class CarriedItemConditionProjection(
	ISessionControl session,
	ItemKernelAuthority kernel,
	ItemArbitration arbitration,
	IKernelItemUseFacts facts)
{
	private const float ConditionStep = 0.01f;
	private readonly KernelWorldGenerationSource _generation = new(kernel);

	internal void Stamp(List<CharacterItemMsg> items, string? container = null)
	{
		foreach (var item in items)
		{
			item.ObservedDecayRevision = item.InstanceId != 0 && kernel.FindItem(item.InstanceId) is { } current && CanUpdate(current, item, container)
				? current.Revision : 0;
			if (item.Contents.Count > 0)
			{
				Stamp(item.Contents, item.ItemId);
			}
		}
	}

	internal void Apply(ulong owner, CharacterDataMsg data)
	{
		var currentLayer = WorldReportGeneration.Relate(_generation.Current, data.Generation) == WorldGenerationRelation.Current;
		var host = session.LocalSteamId;
		var actor = new ActorId(host);
		List<GameCommand>? commands = null;
		HashSet<ulong>? seen = null;
		Visit(data.Items, 0, null, currentLayer && owner != 0 && session.Role == SessionRole.Host);
		if (commands is null)
		{
			return;
		}

		var batch = new CompositeGameCommand(kernel.NextOperationId(), actor, kernel.CurrentRunEpoch, AuthorityKind.HostOnly, commands);
		kernel.TryExecuteHostCommand(batch, host, "carried-decay", out _, out _, arbitration.RebuildCarriedTableFromKernel);

		void Visit(List<CharacterItemMsg> items, ulong parent, string? container, bool validPath)
		{
			foreach (var item in items)
			{
				var observed = item.ObservedDecayRevision;
				item.ObservedDecayRevision = 0;
				if (observed == 0 && item.Contents.Count == 0)
				{
					continue;
				}
				var row = validPath && item.InstanceId != 0 ? kernel.FindItem(item.InstanceId) : null;
				var matches = row is { } r && r.Identity.DefinitionId == item.ItemId && (parent == 0
					? r.Location.Kind == ItemLocationKind.Carried && r.Location.Owner.Value == owner
					: r.Location.Kind == ItemLocationKind.Contained && r.Location.ParentItemId == parent);
				if (matches && observed != 0 && row is { } live && observed == live.Revision && CanUpdate(live, item, container)
					&& (seen ??= []).Add(item.InstanceId))
				{
					(commands ??= []).Add(new UpdateItemStateCommand(kernel.NextOperationId(), actor, kernel.CurrentRunEpoch,
						AuthorityKind.HostOnly, item.InstanceId, live.Data with { Condition = item.Condition }, observed));
				}
				if (item.Contents.Count > 0)
				{
					Visit(item.Contents, item.InstanceId, item.ItemId, matches);
				}
			}
		}
	}

	private bool CanUpdate(ItemState row, CharacterItemMsg item, string? container)
	{
		var previous = row.Data.Condition;
		if (item.Condition is not (>= 0f and <= 1f) || item.Condition == previous
			|| row.Data.Liquids.Count != 0 || item.Liquids.Count != 0 || row.Identity.DefinitionId != item.ItemId)
		{
			return false;
		}

		// Only the committed socket can authorise a charge change. A report cannot install a cell.
		var installed = row.Data.Components.Any(component => component.TypeName == "BatteryItem"
			&& component.Fields.Any(field => field.Name == "batteryType" && field.Kind == ItemComponentFieldKind.String
				&& !string.IsNullOrEmpty(field.StringValue)));
		if (installed ? item.Condition < previous : facts.UsesFuel(item.ItemId))
		{
			return true;
		}
		if (item.Condition > previous)
		{
			return container != null && facts.CanRecharge(container, item.ItemId, installed);
		}
		return facts.ReportsWear(item.ItemId)
			|| (item.Condition == 0f || previous - item.Condition >= ConditionStep) && facts.DecaysCondition(item.ItemId);
	}
}
