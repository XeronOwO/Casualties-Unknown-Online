using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>The owner's native simulation measures passive wear. The host judges only the decrease on the observed carried row.</summary>
internal sealed class CarriedItemConditionProjection(
	ISessionControl session,
	ItemKernelAuthority kernel,
	ItemArbitration arbitration,
	IKernelItemUseFacts facts)
{
	private const float ConditionStep = 0.01f;
	private readonly KernelWorldGenerationSource _generation = new(kernel);

	internal void Stamp(List<CharacterItemMsg> items)
	{
		foreach (var item in items)
		{
			item.ObservedDecayRevision = item.InstanceId != 0 && kernel.FindItem(item.InstanceId) is { } current && IsWear(current, item)
				? current.Revision : 0;
			if (item.Contents.Count > 0)
			{
				Stamp(item.Contents);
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
		Visit(data.Items, 0, currentLayer && owner != 0 && session.Role == SessionRole.Host);
		if (commands is null)
		{
			return;
		}

		var batch = new CompositeGameCommand(kernel.NextOperationId(), actor, kernel.CurrentRunEpoch, AuthorityKind.HostOnly, commands);
		kernel.TryExecuteHostCommand(batch, host, "carried-decay", out _, out _, arbitration.RebuildCarriedTableFromKernel);

		void Visit(List<CharacterItemMsg> items, ulong parent, bool validPath)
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
				if (matches && observed != 0 && row is { } live && observed == live.Revision && IsWear(live, item)
					&& (seen ??= []).Add(item.InstanceId))
				{
					(commands ??= []).Add(new UpdateItemStateCommand(kernel.NextOperationId(), actor, kernel.CurrentRunEpoch,
						AuthorityKind.HostOnly, item.InstanceId, live.Data with { Condition = item.Condition }, observed));
				}
				if (item.Contents.Count > 0)
				{
					Visit(item.Contents, item.InstanceId, matches);
				}
			}
		}
	}

	private bool IsWear(ItemState row, CharacterItemMsg item) => item.Condition is >= 0f and <= 1f && item.Condition < row.Data.Condition
		&& (item.Condition == 0f || row.Data.Condition - item.Condition >= ConditionStep)
		&& row.Data.Liquids.Count == 0 && item.Liquids.Count == 0 && row.Identity.DefinitionId == item.ItemId
		&& facts.DecaysCondition(item.ItemId);
}
