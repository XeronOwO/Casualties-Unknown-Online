using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Converts the reported container tree to kernel facts and identifies the
/// old children a successful report removes.
/// </summary>
internal static class ContainerSyncReport
{
	internal static IReadOnlyList<ContainerChildFact> ChildrenOf(CharacterItemMsg parent)
	{
		var children = new List<ContainerChildFact>();
		AppendChildren(parent, children);
		return children;
	}

	private static void AppendChildren(CharacterItemMsg parent, List<ContainerChildFact> children)
	{
		foreach (var child in parent.Contents)
		{
			children.Add(new ContainerChildFact(child.InstanceId, child.ItemId, parent.InstanceId, ItemKernelCodec.ToKernelData(child)));
			AppendChildren(child, children);
		}
	}

	/// <summary>The omitted descendants are captured before the command changes their custody.</summary>
	internal static IReadOnlyList<ulong> FindDropped(ulong parentId, IReadOnlyList<ContainerChildFact> children, IKernelItemFacts facts)
	{
		var named = children.Select(child => child.InstanceId).Where(id => id != 0).ToHashSet();
		var dropped = new List<ulong>();
		foreach (var id in facts.QueryItems().Keys)
		{
			if (id != parentId && !named.Contains(id) && ItemLocationChain.IsDescendantOf(id, parentId, facts.FindItem))
			{
				dropped.Add(id);
			}
		}

		return dropped;
	}

	internal static void LogDropped(ILogger log, ulong parentId, IReadOnlyList<ulong> dropped)
	{
		if (dropped.Count == 0)
		{
			return;
		}

		log.LogWarning("[ContainerSync] the report for {ParentId} no longer names {Count} item(s) the kernel records inside it ({Items}) — they go Terminal (ReplacedBy); a child that left the container without its own relocation fact dies here.",
			parentId, dropped.Count, string.Join(", ", dropped));
	}
}
