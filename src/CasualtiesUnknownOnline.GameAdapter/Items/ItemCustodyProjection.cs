using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Samples the live scene once a second. <see cref="ItemCustodyComparison"/> reports discrepancies
/// between scene objects and the kernel's custody rows without changing either side.
/// </summary>
internal sealed class ItemCustodyProjection(
	IItemControl items,
	LocalCharacterRestoreQueue restore,
	ILogger<ItemCustodyProjection> log)
{
	private const float IntervalSeconds = 1f;

	private readonly IItemControl _items = items;
	private readonly LocalCharacterRestoreQueue _restore = restore;
	private readonly ILogger<ItemCustodyProjection> _log = log;
	private float _nextAt;
	private bool _reportedClean;

	internal void Tick(ISessionControl session, bool worldItemsPending)
	{
		if (ShouldDefer(worldItemsPending, session.LocalInWorld, _restore.HasPending, _restore.WipePending, _items.IsCarriedInventoryRegistrationDue()))
		{
			_nextAt = 0;
			_reportedClean = false;
			return;
		}

		// A character restore and its carried-inventory registration deliberately span
		// multiple frames. During that hand-over the kernel can already have the saved
		// rows while Unity is still destroying/rebuilding the body, so a sample here is
		// an expected intermediate state rather than evidence of a lost item. Do not
		// hide a later mismatch: the next settled sample runs normally.
		var now = Time.realtimeSinceStartup;
		if (now < _nextAt)
		{
			return;
		}

		_nextAt = now + IntervalSeconds;
		if (!HarmonyTraverse.HasLiveWorld || HarmonyTraverse.IsRegenerating())
		{
			_reportedClean = false;
			return;
		}

		var rows = _items.QueryJudgedItems();
		if (rows.Count == 0)
		{
			// The menu / a world teardown has no judged rows: the next clean world must announce
			// convergence again, or the acceptance wait can only see the previous world's line.
			_reportedClean = false;
			return;
		}

		var objects = LocalObjects();
		// A guest renders the other guests too, even though only the host handshakes with them.
		var mismatches = ItemCustodyComparison.Compare(rows, objects, session.LocalSteamId,
			[.. session.Members.Where(member => member.InWorld).Select(member => member.SteamId)]);
		if (mismatches.Count == 0)
		{
			if (!_reportedClean)
			{
				_reportedClean = true;
				_log.LogInformation("[ItemCustody] rows={Rows} objects={Objects} mismatches=0 — the kernel's rows and this client's objects agree.", rows.Count, objects.Count);
			}

			return;
		}

		_reportedClean = false;
		_log.LogWarning("[ItemCustody] rows={Rows} objects={Objects} mismatches={Count} — the first ones: {Mismatches}",
			rows.Count,
			objects.Count,
			mismatches.Count,
			Describe(mismatches, rows));
	}

	internal static bool ShouldDefer(
		bool worldItemsPending,
		bool localInWorld,
		bool restorePending,
		bool wipePending,
		bool registrationDue) =>
		worldItemsPending || !localInWorld || restorePending || wipePending || registrationDue;

	/// <summary>
	/// Every item object this client currently has, with the kind the projection expects: a row this client owns is REAL, every other is a
	/// DISPLAY it incarnates. The kind is read from the object itself — the two markers the adapter already keeps — so the projection never
	/// decides from a second bookkeeping store, which is the defect it exists to end.
	/// </summary>
	private static List<ItemCustodyComparison.LocalObject> LocalObjects()
	{
		var found = new List<ItemCustodyComparison.LocalObject>();
		var all = Object.FindObjectsOfType<Item>();
		foreach (var item in all)
		{
			var id = item.GetComponent<ItemInstanceId>();
			if (id == null || id.Id == 0) // Unity object — ==
			{
				continue;
			}

			// The marker travels INTO the comparison so a mismatch line can say WHICH display stands for the id: "a World row with a display object"
			// becomes actionable only when the reader knows whether it is a clone render or a standing materialization (ticket
			// a-world-item-is-rendered-by-a-display-object.md, acceptance row 3).
			var cloneRender = item.GetComponent<RemoteCloneRender>(); // Unity object — ==
			var marker = cloneRender != null ? "clone-render" : StandingItems.Is(item) ? "standing" : "";
			found.Add(new ItemCustodyComparison.LocalObject(id.Id, marker.Length > 0, marker));
		}

		return found;
	}

	private static string Describe(IReadOnlyList<ItemCustodyComparison.Mismatch> mismatches, IReadOnlyDictionary<ulong, ItemState> rows)
	{
		var parts = new List<string>();
		var count = 0;
		foreach (var mismatch in mismatches)
		{
			if (count++ == 5)
			{
				break;
			}

			var kind = rows.TryGetValue(mismatch.InstanceId, out var row)
				? $"{row.Location.Kind}:{row.Identity.DefinitionId}:slot={row.Data.SlotIndex}:owner={row.Location.Owner.Value}"
				: "no-row";
			parts.Add(mismatch.Marker.Length == 0
				? $"{mismatch.InstanceId}:{mismatch.Kind}:{kind}"
				: $"{mismatch.InstanceId}:{mismatch.Kind}:{kind}:{mismatch.Marker}");
		}

		return string.Join(", ", parts);
	}
}
