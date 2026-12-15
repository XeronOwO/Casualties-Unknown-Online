using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One affected-side action authorizes one final report for the owner's item and the admitted limb.</summary>
internal sealed class ItemActionGrants
{
	private readonly record struct Admission(ulong Owner, int LimbIndex, string DefinitionId);
	private readonly Dictionary<(ulong Actor, ulong ItemId), Admission> _grants = [];

	internal void Grant(ulong actor, ulong itemId, ulong owner, string definitionId, int limbIndex = -1)
	{
		if (actor != 0 && itemId != 0 && owner != 0)
		{
			_grants.TryAdd((actor, itemId), new Admission(owner, limbIndex, definitionId));
		}
	}

	internal bool TryTake(ulong actor, ulong itemId, out ulong owner, out int limbIndex, out string definitionId)
	{
		var found = _grants.Remove((actor, itemId), out var grant);
		owner = grant.Owner;
		limbIndex = grant.LimbIndex;
		definitionId = grant.DefinitionId;
		return found;
	}

	internal void Reset() => _grants.Clear();

	internal int Count => _grants.Count;
}
