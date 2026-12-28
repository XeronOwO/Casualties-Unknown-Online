using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The crafting-domain surface packet handlers operate on — implemented by
/// CraftSyncService (the seventh control surface, the IModsControl precedent).
/// Handlers depend on this narrow interface instead of the concrete service,
/// which keeps the constructor graph acyclic (abstract extraction, user rule).
/// The craft apply cannot live in ItemService — that file sits at the
/// 600-line architecture gate — so the domain has its own service composing
/// ItemService's crafting seams.
/// </summary>
public interface ICraftControl
{
	// ===== Report side (the adapter's local compute reports here) =====

	/// <summary>One crafting operation completed locally (Recipe.TryMake / CombineItems / LiquidTransfer.Finish) — the complete terminal state: guest → host report; host → local apply + broadcast relay.</summary>
	void ReportCraft(CraftReportMsg msg);

	void SendRecipeUnlock(int recipeIndex);

	void RecordFirstCraft(int recipeIndex);

	void SendRecipeUnlockSetToHost();

	void SendRecipeUnlockSnapshot(ulong targetSteamId);

	void PumpRecipeUnlockFallback(long nowMs);

	void FireCraftReportReceived(ulong sender, CraftReportMsg msg);

	void FireRecipeUnlockReceived(ulong sender, RecipeUnlockMsg msg);

	void FireRecipeUnlockSnapshotReceived(ulong sender, RecipeUnlockSnapshotMsg msg);

	/// <summary>Rebuild this player's native table from accepted facts and local irreversible uses.</summary>
	void ReapplyRecipeProgress();

	event Action<int>? RecipeUnlockReceived;

	event Action<IReadOnlyList<int>>? RecipeUnlockSetReceived;

	event Action<IReadOnlyList<int>>? MadeBeforeReceived;
}
