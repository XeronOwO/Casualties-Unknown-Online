using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Synchronizes irreversible blueprint unlocks and shared Intelligence-based recipe visibility.</summary>
internal sealed class RecipeKnowledgeSyncService(
	ISessionControl session, PacketSender sender, ItemKernelAuthority kernelAuthority,
	ILogger log, INativeWorldFacts? nativeWorldFacts = null) : IDisposable
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private readonly INativeWorldFacts? _nativeWorldFacts = nativeWorldFacts;
	private readonly ILogger _log = log;
	private readonly PendingReportFallback _recipeFallback = new(session);
	private const int MaxRecipeSetReports = 3;
	private readonly Dictionary<int, int> _uncarriedRecipes = [];
	private readonly Dictionary<int, int> _uncarriedSharedRecipes = [];
	private readonly HashSet<int> _sharedRecipeIndexes = [];
	private ulong _recipeKnowledgeEpoch = kernelAuthority.CurrentRunEpoch.Value;

	public event Action<int>? RecipeUnlockReceived;
	public event Action<IReadOnlyList<int>>? RecipeUnlockSetReceived;
	public event Action<ulong, IReadOnlyList<int>>? SharedRecipeVisibilityReceived;

	public void SendRecipeUnlock(int recipeIndex)
	{
		EnsureRecipeKnowledgeEpoch();
		if (_session.Role == SessionRole.Guest)
		{
			// The unlock is irreversible on THIS side (the blueprint is spent) and
			// the live report below is one-shot, so the index is armed for the
			// fallback cadence BEFORE the session check: an unlock made while the
			// session is still coming up must still go out with the set once there
			// is a session to report into (the pump fires only while one is
			// active). A fresh arm starts that index's window budget over.
			_uncarriedRecipes[recipeIndex] = 0;
		}

		if (!_session.SessionActive)
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			FireRecipeUnlockReceived(_session.LocalSteamId, recipeIndex);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.RecipeUnlock, new RecipeUnlockMsg { RecipeIndex = recipeIndex });
		}
	}

	/// <inheritdoc />
	public void ReportSharedRecipeVisibility(IReadOnlyList<int> recipeIndexes)
	{
		EnsureRecipeKnowledgeEpoch();
		if (recipeIndexes.Count == 0 || !_session.SessionActive)
		{
			return;
		}

		var learned = new List<int>();
		foreach (var index in recipeIndexes)
		{
			if (index < 0 || !_sharedRecipeIndexes.Add(index))
			{
				continue;
			}

			learned.Add(index);
			if (_session.Role == SessionRole.Guest)
			{
				_uncarriedSharedRecipes[index] = 0;
			}
		}

		if (learned.Count == 0)
		{
			return;
		}

		SharedRecipeVisibilityReceived?.Invoke(_recipeKnowledgeEpoch, learned);
		_log.LogInformation("[Crafting] {Sender} made {Count} recipe(s) visible to the run through Intelligence.",
			_session.LocalSteamId, learned.Count);

		if (_session.Role == SessionRole.Host)
		{
			BroadcastRecipeSnapshot(excludeSteamId: 0);
		}
		else
		{
			SendRecipeUnlockSetToHost();
		}
	}

	public void FireRecipeUnlockReceived(ulong sender, int recipeIndex) => TryApplyReportedUnlock(sender, recipeIndex);

	/// <summary>
	/// The one apply path for an unlock: judge the report, apply it here (every side sets its own
	/// static) and, on the host, relay it. Returns whether it was APPLIED — a refused index is not,
	/// which is the count the set merge reports and the reason the two callers read one verdict
	/// instead of counting a refusal as learned.
	/// </summary>
	private bool TryApplyReportedUnlock(ulong sender, int recipeIndex)
	{
		if (!MayApplyReportedUnlock(sender, recipeIndex))
		{
			return false; // refused by name in the log: nothing applied here, nothing relayed
		}

		RecipeUnlockReceived?.Invoke(recipeIndex); // every side applies its own static
		if (_session.Role == SessionRole.Host)
		{
			if (sender == _session.LocalSteamId)
			{
				_session.Broadcast(NetMsg.RecipeUnlock, new RecipeUnlockMsg { RecipeIndex = recipeIndex });
			}
			else
			{
				_session.BroadcastExcept(sender, NetMsg.RecipeUnlock, new RecipeUnlockMsg { RecipeIndex = recipeIndex });
			}
		}

		return true;
	}

	/// <summary>
	/// Host: may this reported index be applied at all? The unlock is irreversible and
	/// every side writes <c>Recipes.recipes[index].INT = 0</c> onto its OWN table, so an
	/// index this host's table does not have is a latch no side can serve — the census
	/// row's gap was that the live report path compared it with nothing (the snapshot
	/// merge at least unioned against the host's known set). The anchor is the HOST's
	/// own recipe table, entry by entry, which is the very table every other side is
	/// then asked to write.
	///
	/// The host's own unlock and every guest-side apply are not this rule's business.
	/// A read that FAILED (no live world yet, or no reader registered in this
	/// composition) is NOT a refusal: the report applies as before and the reason is
	/// named, because a build without a native-fact reader would otherwise lose every
	/// member's unlock.
	/// </summary>
	private bool MayApplyReportedUnlock(ulong sender, int recipeIndex)
	{
		if (_session.Role != SessionRole.Host || sender == _session.LocalSteamId)
		{
			return true;
		}

		var fields = _nativeWorldFacts?.CaptureRunFields();
		if (fields is null || fields.Value.Failure is not null)
		{
			_log.LogWarning("[Crafting] {Sender} reported recipe {Index} unlocked, but this host has no live recipe table to judge it against ({Reason}) — the report is applied as before.",
				sender, recipeIndex, fields?.Failure ?? "no native-fact reader is registered");
			return true;
		}

		foreach (var row in fields.Value.Recipes)
		{
			if (row.Index == recipeIndex)
			{
				return true;
			}
		}

		_log.LogWarning("[Crafting] refused {Sender}'s recipe {Index}: this host's table has no such recipe ({Count} entries) — nothing applied, nothing relayed.",
			sender, recipeIndex, fields.Value.Recipes.Count);
		return false;
	}

	// ===== The absolute unlock set (I6): the host's backfill and the guest's re-report =====
	public void SendRecipeUnlockSnapshot(ulong targetSteamId)
	{
		EnsureRecipeKnowledgeEpoch();
		if (_session.Role != SessionRole.Host || targetSteamId == 0)
		{
			return;
		}

		if (!TryCaptureRecipeSnapshot(out var snapshot))
		{
			_log.LogWarning("[Crafting] no live recipe table to read this host's recipe state from — {Peer} receives no recipe snapshot.", targetSteamId);
			return;
		}

		if (snapshot.RecipeIndexes.Count == 0 && snapshot.SharedRecipeIndexes.Count == 0)
		{
			return;
		}

		_sender.Send(targetSteamId, NetMsg.RecipeUnlockSnapshot, snapshot);
		_log.LogInformation("[Crafting] sent {Unlocks} unlocked and {Shared} shared recipe(s) to {Peer} for run {RunEpoch}.",
			snapshot.RecipeIndexes.Count, snapshot.SharedRecipeIndexes.Count, targetSteamId, snapshot.RunEpoch);
	}

	public void SendRecipeUnlockSetToHost()
	{
		EnsureRecipeKnowledgeEpoch();
		if (_session.Role != SessionRole.Guest || !_session.SessionActive)
		{
			return;
		}

		if (!TryCaptureRecipeSnapshot(out var snapshot))
		{
			// No live table to read, or nothing unlocked: nothing to report. A
			// table that cannot be read is NOT an empty one, so the unconfirmed
			// index survives to the next cycle — and says why it could not go out.
			_log.LogDebug("[Crafting] {Count} unconfirmed recipe unlock(s) could not be re-reported: the live recipe table is {State}.",
				PendingRecipeReportCount, "not readable");
			return;
		}

		if (snapshot.RecipeIndexes.Count == 0 && snapshot.SharedRecipeIndexes.Count == 0)
		{
			_log.LogDebug("[Crafting] {Count} unconfirmed recipe report(s) have no current table entries to send.", PendingRecipeReportCount);
			return;
		}

		_sender.Send(_session.HostSteamId, NetMsg.RecipeUnlockSnapshot, snapshot);
		_log.LogInformation("[Crafting] reported {Unlocks} unlocked and {Shared} shared recipe(s) to the host for run {RunEpoch}.",
			snapshot.RecipeIndexes.Count, snapshot.SharedRecipeIndexes.Count, snapshot.RunEpoch);
	}

	public void PumpRecipeUnlockFallback(long nowMs)
	{
		EnsureRecipeKnowledgeEpoch();
		_recipeFallback.Pump(nowMs, PendingRecipeReportCount, ResendOwnRecipeUnlockSet);
	}

	/// <summary>
	/// One fallback window elapsed with at least one unlock still unconfirmed:
	/// charge the window to every unconfirmed index, drop (and NAME) the ones whose
	/// budget is spent, then re-report this side's absolute set. Dropping is what
	/// makes the fallback BOUNDED: an index this host's table does not have can
	/// never come back in its set, so retrying it forever would be one small message
	/// every minute for the rest of the session with nothing to converge on. The
	/// first window is what heals a swallowed send, so what is dropped here is the
	/// residue the host's own table refused, not a lost report.
	/// </summary>
	private void ResendOwnRecipeUnlockSet()
	{
		ChargeRecipeReportWindow(_uncarriedRecipes, "unlock");
		ChargeRecipeReportWindow(_uncarriedSharedRecipes, "shared visibility");

		if (PendingRecipeReportCount == 0)
		{
			_recipeFallback.Reset();
			return;
		}

		SendRecipeUnlockSetToHost();
	}

	private void ChargeRecipeReportWindow(Dictionary<int, int> pending, string kind)
	{
		foreach (var index in pending.Keys.ToArray())
		{
			var spent = pending[index] + 1;
			if (spent > MaxRecipeSetReports)
			{
				pending.Remove(index);
				_log.LogWarning("[Crafting] recipe {Index} {Kind} is still not carried by the host's set after {Attempts} re-report(s) — the re-report stops for it.",
					index, kind, MaxRecipeSetReports);
				continue;
			}

			pending[index] = spent;
		}
	}

	public void FireRecipeUnlockSnapshotReceived(ulong sender, ulong runEpoch, IReadOnlyList<int> recipeIndexes, IReadOnlyList<int> sharedRecipeIndexes)
	{
		EnsureRecipeKnowledgeEpoch();
		if (runEpoch != _recipeKnowledgeEpoch)
		{
			_log.LogWarning("[Crafting] refused recipe snapshot from {Sender} for run {ReportedEpoch}; current run is {CurrentEpoch}.",
				sender, runEpoch, _recipeKnowledgeEpoch);
			return;
		}

		if (_session.Role == SessionRole.Guest)
		{
			ApplyUnlockSet(sender, recipeIndexes);
			ApplySharedRecipeSet(sender, runEpoch, sharedRecipeIndexes);
			return;
		}

		MergeGuestUnlockSet(sender, recipeIndexes);
		MergeGuestSharedRecipeSet(sender, runEpoch, sharedRecipeIndexes);
	}

	/// <summary>
	/// Guest: the host's authoritative set applies silently and idempotently
	/// (the adapter writes INT = 0 and shows no alert — the receiver performed no
	/// unlock), and carrying this side's own set is the answer that ends the
	/// re-report.
	/// </summary>
	private void ApplyUnlockSet(ulong sender, IReadOnlyList<int> recipeIndexes)
	{
		if (recipeIndexes.Count > 0)
		{
			RecipeUnlockSetReceived?.Invoke([.. recipeIndexes]);
			_log.LogInformation("[Crafting] applied {Count} unlocked recipe(s) from {Sender}'s set.", recipeIndexes.Count, sender);
			ConfirmOwnRecipeUnlockSet(recipeIndexes);
		}

	}

	/// <summary>
	/// Guest: a host's shared-visibility set is monotonic within one run. Apply
	/// only new indexes, and let the adapter write <c>specialKnown</c> while
	/// preserving each recipe's native INT requirement.
	/// </summary>
	private void ApplySharedRecipeSet(ulong sender, ulong runEpoch, IReadOnlyList<int> recipeIndexes)
	{
		if (recipeIndexes.Count == 0)
		{
			return;
		}

		var learned = new List<int>();
		foreach (var index in recipeIndexes)
		{
			if (index >= 0 && _sharedRecipeIndexes.Add(index))
			{
				learned.Add(index);
			}
		}

		ConfirmOwnSharedRecipeSet(recipeIndexes);
		if (learned.Count == 0)
		{
			return;
		}

		SharedRecipeVisibilityReceived?.Invoke(runEpoch, learned);
		_log.LogInformation("[Crafting] applied {Count} shared recipe(s) from {Sender}'s run set.", learned.Count, sender);
	}

	/// <summary>
	/// The host's set arrived: every index it carries is CONFIRMED and leaves the
	/// unconfirmed table, so the re-report stops once the last of them is answered.
	/// An index the set does not carry is left to the budget in
	/// <see cref="ResendOwnRecipeUnlockSet"/> — never cleared against a set that
	/// merely did not mention it — and an unlock made while the previous report was
	/// in flight was armed after it, so it keeps the fallback alive.
	/// </summary>
	private void ConfirmOwnRecipeUnlockSet(IReadOnlyList<int> hostSet)
	{
		if (_uncarriedRecipes.Count == 0)
		{
			return;
		}

		var carried = new HashSet<int>(hostSet);
		var confirmed = 0;
		foreach (var index in _uncarriedRecipes.Keys.ToArray())
		{
			if (carried.Contains(index) && _uncarriedRecipes.Remove(index))
			{
				confirmed++;
			}
		}

		if (confirmed == 0)
		{
			return;
		}

		if (PendingRecipeReportCount == 0)
		{
			_recipeFallback.Reset();
		}

		_log.LogDebug("[Crafting] the host's set carries {Confirmed} of this guest's reported unlock(s); {Remaining} recipe report(s) remain.",
			confirmed, PendingRecipeReportCount);
	}

	/// <summary>
	/// Host: a guest's ABSOLUTE set. Every index this host's live table does not
	/// already hold goes through the ORDINARY unlock path — apply locally (the
	/// adapter's write, with the alert only on a real learn) and relay to the
	/// other members, source excluded — so the merge adds no second apply path, a
	/// repeated set costs one comparison, and an index whose recipe this host does
	/// not have is refused BY NAME before the apply the live report uses, so
	/// nothing is applied and nothing is relayed for it. A set that cannot be compared (no live table) is NOT
	/// applied blindly: the reporter's entry stays pending on its side and comes
	/// back on the next cycle.
	/// </summary>
	private void MergeGuestUnlockSet(ulong sender, IReadOnlyList<int> recipeIndexes)
	{
		if (recipeIndexes.Count == 0)
		{
			return;
		}

		var held = CaptureUnlockedRecipes();
		if (held is null)
		{
			_log.LogWarning("[Crafting] {Sender} reported {Count} unlocked recipe(s) but this host has no live recipe table — the set is not judged.", sender, recipeIndexes.Count);
			return;
		}

		var known = new HashSet<int>(held);
		var learned = 0;
		foreach (var index in recipeIndexes)
		{
			if (!known.Add(index))
			{
				continue; // this host already holds it — the merge is a union, never a re-lock
			}

			if (TryApplyReportedUnlock(sender, index))
			{
				learned++;
			}
		}

		_log.LogInformation("[Crafting] {Sender}'s unlock set: {Total} reported, {Learned} this host had not learned.", sender, recipeIndexes.Count, learned);
	}

	/// <summary>
	/// Host: merge a member's Intelligence-based visibility set after checking
	/// every identity against this host's live recipe table. The host applies the
	/// union locally and relays its complete set to the other members. A full
	/// answer returns to the reporter so the guest's bounded fallback can stop.
	/// </summary>
	private void MergeGuestSharedRecipeSet(ulong sender, ulong runEpoch, IReadOnlyList<int> recipeIndexes)
	{
		if (recipeIndexes.Count == 0)
		{
			return;
		}

		var fields = _nativeWorldFacts?.CaptureRunFields();
		if (fields is null || fields.Value.Failure is not null)
		{
			_log.LogWarning("[Crafting] {Sender} reported {Count} shared recipe(s), but this host's recipe table is unreadable ({Reason}) — nothing is applied.",
				sender, recipeIndexes.Count, fields?.Failure ?? "no native-fact reader is registered");
			return;
		}

		var available = new HashSet<int>(fields.Value.Recipes.Select(row => row.Index));
		var learned = new List<int>();
		foreach (var index in recipeIndexes)
		{
			if (!available.Contains(index))
			{
				_log.LogWarning("[Crafting] refused {Sender}'s shared recipe index {Index}: this host's table does not contain it.", sender, index);
				continue;
			}

			if (_sharedRecipeIndexes.Add(index))
			{
				learned.Add(index);
			}
		}

		if (learned.Count > 0)
		{
			SharedRecipeVisibilityReceived?.Invoke(runEpoch, learned);
			_log.LogInformation("[Crafting] accepted {Count} shared recipe(s) from {Sender}.", learned.Count, sender);
			BroadcastRecipeSnapshot(sender);
		}

		// This is the set acknowledgement as well as the host's absolute state.
		SendRecipeUnlockSnapshot(sender);
	}

	private bool TryCaptureRecipeSnapshot(out RecipeUnlockSnapshotMsg snapshot)
	{
		var unlocked = _nativeWorldFacts?.CaptureUnlockedRecipeIndexes();
		var sharedKnown = _nativeWorldFacts?.CaptureSharedRecipeVisibilityIndexes();
		if (unlocked is null || sharedKnown is null)
		{
			snapshot = null!;
			return false;
		}

		_sharedRecipeIndexes.UnionWith(sharedKnown);
		snapshot = new RecipeUnlockSnapshotMsg
		{
			RunEpoch = _recipeKnowledgeEpoch,
			RecipeIndexes = [.. unlocked],
			SharedRecipeIndexes = [.. _sharedRecipeIndexes.OrderBy(index => index)],
		};
		return true;
	}

	private void BroadcastRecipeSnapshot(ulong excludeSteamId)
	{
		if (!TryCaptureRecipeSnapshot(out var snapshot))
		{
			_log.LogWarning("[Crafting] cannot broadcast shared recipe visibility because this host's recipe table is unreadable.");
			return;
		}

		if (excludeSteamId == 0)
		{
			_session.Broadcast(NetMsg.RecipeUnlockSnapshot, snapshot);
		}
		else
		{
			_session.BroadcastExcept(excludeSteamId, NetMsg.RecipeUnlockSnapshot, snapshot);
		}
	}

	private void ConfirmOwnSharedRecipeSet(IReadOnlyList<int> hostSet)
	{
		if (_uncarriedSharedRecipes.Count == 0)
		{
			return;
		}

		var carried = new HashSet<int>(hostSet);
		var confirmed = 0;
		foreach (var index in _uncarriedSharedRecipes.Keys.ToArray())
		{
			if (carried.Contains(index) && _uncarriedSharedRecipes.Remove(index))
			{
				confirmed++;
			}
		}

		if (PendingRecipeReportCount == 0)
		{
			_recipeFallback.Reset();
		}

		if (confirmed > 0)
		{
			_log.LogDebug("[Crafting] the host's set carries {Confirmed} of this guest's shared recipe(s); {Remaining} report(s) remain.",
				confirmed, PendingRecipeReportCount);
		}
	}

	private int PendingRecipeReportCount => _uncarriedRecipes.Count + _uncarriedSharedRecipes.Count;

	private void EnsureRecipeKnowledgeEpoch()
	{
		var currentEpoch = _kernelAuthority.CurrentRunEpoch.Value;
		if (currentEpoch == _recipeKnowledgeEpoch)
		{
			return;
		}

		_recipeKnowledgeEpoch = currentEpoch;
		_sharedRecipeIndexes.Clear();
		_uncarriedRecipes.Clear();
		_uncarriedSharedRecipes.Clear();
		_recipeFallback.Reset();
		_log.LogInformation("[Crafting] cleared recipe sync state for new run {RunEpoch}.", currentEpoch);
	}

	/// <summary>This composition's live recipe table, or null when no reader is registered / no live table exists — never an empty set standing in for "could not read".</summary>
	private IReadOnlyList<int>? CaptureUnlockedRecipes() => _nativeWorldFacts?.CaptureUnlockedRecipeIndexes();

	/// <inheritdoc />

	public void Dispose() => _recipeFallback.Unbind();
}
