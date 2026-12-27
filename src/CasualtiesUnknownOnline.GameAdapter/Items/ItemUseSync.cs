using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// The item-fact report side (the domain owner): an item was USED
/// (Body.UseItemInHand — the LMB click on a usable item; Body.UseItem — the
/// radial-menu drag and the recipe consumption), or its persistent state changed
/// without a use (the gun chain's transitions). Native destruction reports the
/// final use of an item that breaks at zero. Other uses carry the post-use
/// digest. A USE report claims the gesture and travels under its own wire
/// kind, so the host judges it by the item's own data; a STATE report claims no use
/// and travels as the plain state report. The host validates the state against the
/// item's transfer-table entry, adopts a matching evidence (the guest is the fact
/// source for its own body) and sends an ItemCorrection when it diverges.
/// Usage itself is never rejected by the domain — the use CLAIM is what the
/// admission seam can refuse, and a refusal settles the recorded state back. The
/// host's OWN fact needs no arbitration (its local object IS the fact) — it
/// broadcasts the full carried item instead, so the peers' clones of the host flip
/// the moment the fact lands.
/// <para>
/// A STANDING item object takes the chain's third route, added with the
/// cross-player eat: the use ran against another member's carried item's local
/// incarnation, so its post-use state is a fact about THAT member's item and
/// goes back through the host instead of being published as this side's own.
/// </para>
/// </summary>
internal sealed class ItemUseSync(
	IItemControl items,
	ISessionControl session,
	ItemIdAllocator ids,
	IPlayerInteractionControl playerInteraction,
	ISolidFoodSemantics solidFoodSemantics,
	ILogger<ItemUseSync> log)
{
	private readonly IItemControl _items = items;
	private readonly ISessionControl _session = session;
	private readonly ItemIdAllocator _ids = ids;
	private readonly IPlayerInteractionControl _playerInteraction = playerInteraction;
	private readonly ISolidFoodSemantics _solidFoodSemantics = solidFoodSemantics;
	private readonly ILogger<ItemUseSync> _log = log;

	internal void OnItemUsed(Item item) => Report(item, claimsNativeUse: true);

	internal static bool EndsWithNativeRemoval(float condition, bool usable, bool destroyAtZero) =>
		usable && destroyAtZero && float.IsFinite(condition) && condition <= 0f;

	/// <summary>
	/// The STATE half of the same route: an item's persistent state changed without one
	/// of the game's two guarded use call sites having run (the gun chain's rack, safety,
	/// load, unload and timed auto-rack transitions — <see cref="GunStateSync"/>). The
	/// report must not CLAIM a use: it travels as the plain state report, which the host
	/// admits as the holder's own fact. Sending it as a use would let the native-use bound
	/// refuse a legitimate transition of a gun whose own data does not mark it usable
	/// (<c>ItemInfo.usable</c> is the use guard, not a state-transition guard).
	/// </summary>
	internal void OnItemStateChanged(Item item) => Report(item, claimsNativeUse: false);

	/// <summary>The meal's one report leaves after the native delegate and replacement observation have both finished.</summary>
	internal void ReportMeal(ulong itemId, string definition, float condition, bool spent, SolidFoodReplacement replacement)
	{
		if (SolidFoodAdmission.IsFeedable(_solidFoodSemantics, definition))
		{
			_playerInteraction.SendItemActionOutcome(itemId, condition, consumed: spent && !replacement.IsReplacement,
				replacementItemId: replacement.ItemId, replacementCondition: replacement.Condition);
		}
	}

	// The last stroke can overdraw a battery. Item.HandleDecay clamps it on
	// the following update, after the use hook has already captured it.
	private static float ReportedCondition(Item item) =>
		item.Stats.autoAttack && item.condition < 0f && float.IsFinite(item.condition) && !item.Stats.destroyAtZeroCondition
			? 0f
			: item.condition;

	private void Report(Item item, bool claimsNativeUse)
	{
		// A standing copy belongs to the giver. The use hook runs before the meal can read any replacement.
		if (StandingItems.Is(item) || CallContext.IsWithin(CallContext.Origin.ItemReplacementCreation))
		{
			return;
		}

		var idComp = item.GetComponent<ItemInstanceId>();
		if (idComp == null || idComp.Id == 0) // Unity object — ==; unbound items have no table entry to arbitrate
		{
			// A trap can hit a loose item before the ground census or Item.Start. Both
			// capture the changed state and skip tagged objects; a correction creates no row.
			if (_session.Role != SessionRole.Host || ItemWorldSync.IsWorldItem(item))
			{
				return;
			}

			// Only the host's carried starting supplies may need a lazy id here.
			if (_ids.EnsureId(item) == 0)
			{
				return; // still generating — no allocation possible
			}

			idComp = item.GetComponent<ItemInstanceId>();
		}

		// The game destroys the exhausted instance on its next update. Publishing
		// the intermediate zero makes every observer run that destruction too.
		if (claimsNativeUse && EndsWithNativeRemoval(item.condition, item.Stats.usable, item.Stats.destroyAtZeroCondition))
		{
			idComp!.ExhaustedByUse = true;
			return;
		}

		if (_session.Role == SessionRole.Host && _session.SessionActive)
		{
			var capture = ItemStateCodec.CaptureItem(item, ItemStateCodec.SlotOf(item));
			if (claimsNativeUse)
			{
				capture.Condition = ReportedCondition(item);
			}

			if (ItemWorldSync.IsWorldItem(item))
			{
				// A WORLD item used in place (a ground canister): the local copy
				// IS the fact — the peers' world copies adopt it via the
				// correction path (#194; the carried-fact broadcast below never
				// touched the world copies, so the two sides' canisters diverged
				// permanently).
				_items.SendWorldItemCorrection(_session.LocalSteamId, capture);
				_log.LogInformation("[ItemUsed] {Type} (id {ItemId}) — world item, peers corrected.", item.id, idComp!.Id);
				return;
			}

			// The host's own fact — broadcast the full carried item (SlotOf
			// resolves the hand slot or the wear limb; -1 = unresolvable, the
			// receiver keeps the fact table's slot).
			_items.SendItemCarriedSync(_session.LocalSteamId, capture);
			_log.LogInformation("[ItemUsed] {Type} (id {ItemId}) — host fact broadcast.", item.id, idComp.Id);
			return;
		}

		if (claimsNativeUse)
		{
			var digest = ItemStateCodec.CaptureDigest(item);
			digest.Condition = ReportedCondition(item);
			_items.SendItemUse(idComp.Id, digest);
			_log.LogInformation("[ItemUsed] {Type} (id {ItemId}) reported (use digest).", item.id, idComp.Id);
		}
		else
		{
			_items.SendItemState(idComp.Id, ItemStateCodec.CaptureDigest(item));
			_log.LogInformation("[ItemState] {Type} (id {ItemId}) reported as a state change — no use claimed.", item.id, idComp.Id);
		}
	}
}
