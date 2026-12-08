using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// One validated cross-player use, executed: the family for the gesture's ENTRY,
/// that family's branch, the commit the branch leaves and the authoritative result.
/// Split from <see cref="PlayerItemUseService"/> at the architecture line gate so
/// the session surface (requests, participant checks, the affected side's outcome
/// report) and the use itself read apart.
/// <para>
/// The entry is the one input a request can carry that the item's own data cannot:
/// a container the game marks both ways — a drinkable bag holding a health-usable
/// liquid — is the inventory use's drink AND the wound view's topical application,
/// and only the gesture says which was made (decision 246). The family comes from
/// <see cref="ItemUseFamilyClassifier"/>, asked ONCE; no branch below re-asks a
/// predicate to decide a different family.
/// </para>
/// <para>
/// The migrated families commit no target body state: the drain a topical or drink
/// gesture measured travels to the affected side, whose own client runs the
/// liquids' own <c>onHealthUse</c>/<c>onDrink</c>, and the eat and limb tool run
/// entirely there. The host's part of those is the admission the outcome report is
/// matched against plus the one result it publishes from that report.
/// </para>
/// </summary>
internal sealed class PlayerItemUseExecution(
	ISessionControl session,
	PlayerCharacterAccess characters,
	IItemControl items,
	IHostRules hostRules,
	IPlayerInteractionVisibility visibility,
	PlayerInteractionResultAuthority resultAuthority,
	PlayerItemUseCommit commit,
	PlayerItemActionOutcomeService outcomes,
	ILimbUseSemantics limbUseSemantics,
	IConsumeSemantics consumeSemantics,
	IWearSemantics wearSemantics,
	ISolidFoodSemantics solidFoodSemantics,
	ILocalizationService localization,
	ILogger log,
	FleshRebuilderSettlement rebuilder,
	IMedicalOperationControl bodyChecks,
	Action<ulong, ulong, ulong, RefusalReason> notifyRefused)
{
	private readonly ISessionControl _session = session;
	private readonly PlayerCharacterAccess _characters = characters;
	private readonly IItemControl _items = items;
	private readonly PlayerInteractionResultAuthority _resultAuthority = resultAuthority;
	private readonly PlayerItemUseCommit _commit = commit;
	private readonly PlayerItemActionOutcomeService _outcomes = outcomes;
	private readonly ILimbUseSemantics _limbUseSemantics = limbUseSemantics;
	private readonly IConsumeSemantics _consumeSemantics = consumeSemantics;
	private readonly IWearSemantics _wearSemantics = wearSemantics;
	private readonly ISolidFoodSemantics _solidFoodSemantics = solidFoodSemantics;
	private readonly ILocalizationService _localization = localization;
	private readonly ILogger _log = log;

	/// <summary>
	/// One refusal, in the ONE shape both readers need: the operator's line is a catalogue KEY plus its argument (rendered by
	/// whoever reads it, in that reader's language), and the host's log names the same key and, at Debug, the sentence it will
	/// become — so the two cannot drift into two copies of the same wording. The per-site Warning above it keeps the ids that
	/// locate the refusal; this line keeps the wording answerable.
	/// </summary>
	private RefusalReason RefuseItemUse(string labelKey, string? argument = null)
	{
		var rendered = _localization.Format(labelKey);
		_log.LogDebug("[ItemUse] the operator will read: {Reason}{WithArg}", rendered, argument is null ? string.Empty : $" (arg: {argument})");
		var key = labelKey;
		return new RefusalReason(key, argument);
	}

	/// <summary>
	/// Shared cross-player use execution. The kernel authoritative item is
	/// consumed/updated on <paramref name="user"/>'s character data, the body
	/// effect is applied to <paramref name="target"/>'s character data, and the
	/// result event is published for both participants. The item lookup and
	/// replacement are recursive so container-nested remote items (trash bags,
	/// backpacks) work exactly like direct slots.
	/// </summary>
	/// <summary>
	/// Runs one cross-player use. Returns null when it applied, or the short player-facing reason it did not — the
	/// reason is what the operator's own screen shows (the host's log keeps its own detailed line), so it stays a
	/// phrase rather than a sentence.
	/// </summary>
	internal RefusalReason? TryExecute(
		ulong user,
		ulong target,
		ulong itemInstanceId,
		int limbIndex,
		float doseMl,
		ItemUseEntry entry,
		bool requireUserConscious)
	{
		if (!_characters.IsInWorld(user) || !_characters.IsInWorld(target))
		{
			_log.LogWarning("[ItemUse] refused: {User} or {Target} is not in-world.", user, target);
			return RefuseItemUse("refusal.not_in_world");
		}

		var userData = _characters.GetCharacterData(user);
		var targetData = _characters.GetCharacterData(target);
		if (userData is null || targetData is null)
		{
			_log.LogWarning("[ItemUse] refused: no character snapshot for {User}/{Target}.", user, target);
			return RefuseItemUse("refusal.no_character_data");
		}

		if (requireUserConscious
			&& (userData.Health is not { } userHealth || !userHealth.Conscious || !userHealth.Alive))
		{
			_log.LogInformation("[ItemUse] refused: {User} is not conscious/alive and cannot use an item.", user);
			return RefuseItemUse("refusal.user_not_conscious");
		}

		CharacterItemMsg? originalItem;
		if (itemInstanceId != 0)
		{
			if (!CarriedItemUseTree.TryFind(userData.Items, itemInstanceId, out originalItem))
			{
				_log.LogWarning("[ItemUse] refused: {User} has no usable consumable (requested {ItemId}).", user, itemInstanceId);
				return RefuseItemUse("refusal.not_carrying_the_item");
			}
		}
		else
		{
			originalItem = CarriedItemUseTree.FindFirstUsable(userData.Items, entry, _limbUseSemantics, _consumeSemantics, _wearSemantics, _solidFoodSemantics);
			if (originalItem is null)
			{
				_log.LogWarning("[ItemUse] refused: {User} has no usable consumable to auto-select.", user);
				return RefuseItemUse("refusal.nothing_usable");
			}
		}

		// The ONE family verdict for this request: the entry (which gesture the player
		// made) x the item's own data. The two entries can put the same item in
		// different families — a drinkable bag holding a health-usable liquid is the
		// inventory use's drink and the wound view's topical application — and that is
		// the item being two actions, not a disagreement to arbitrate by order.
		var family = ItemUseFamilyClassifier.Classify(
			entry, originalItem.ItemId, originalItem.Liquids, _limbUseSemantics, _consumeSemantics, _wearSemantics, _solidFoodSemantics);

		// A condition-costing family (wear, eat, limb tool) spends the item's
		// condition, so an item with none left is not carried. The liquid families are
		// not gated here: their condition IS the fill level, so an empty container
		// carries no stacks to draw and the rules are false for it already.
		var carried = family != ItemUseFamily.None
			&& (originalItem.Condition > 0f || family is not (ItemUseFamily.Wear or ItemUseFamily.SolidFood or ItemUseFamily.LimbTool));
		if (!carried)
		{
			// The solid-food family REFUSES only the shape it cannot carry. A replacement-object action
			// (EatsAndReplaces) used to be that shape, and is not any more: the hand-feed arrangement (user ruling
			// 2026-10-25, "eat from my hand") made the object reach the item's OWNER instead of the eater's world —
			// the eating client watches the object the delegate creates, destroys it there and reports the
			// definition, and the owner's own item becomes it in place at the same slot. So this branch is now the
			// plain "empty or not this gesture's family" refusal, and the family chain decides below.
			_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) is empty or is not a family this {Entry} gesture carries.", originalItem.ItemId, originalItem.InstanceId, entry);
			return RefuseItemUse("refusal.cannot_be_used_this_way");
		}

		// The TARGET's gate, asked AFTER the family is known because the rule is the family's: a body must be alive to
		// receive anything, and only the two families where the TARGET consumes the item (drink, eat) need it
		// conscious. Bandaging, splinting, injecting and applying a topical are exactly what an UNCONSCIOUS teammate
		// needs, so the old blanket "the target must be conscious" refused the case the medical gesture exists for
		// (the user's 2026-10-24 finding: the native gate it was copied from tests the LOCAL body, i.e. the actor).
		if (targetData.Health is not { } targetHealth || !targetHealth.Alive)
		{
			_log.LogInformation("[ItemUse] refused: {Target} is not alive and cannot receive an item.", target);
			return RefuseItemUse("refusal.patient_is_dead");
		}

		// DECISION 270: being ASLEEP is not the refusal condition; being unconscious from injury is. The two states look identical in every other field
		// this snapshot carries (Conscious false, a low consciousness value), which is why the target's own client reports `Sleeping` explicitly — it is
		// the only side that can read the body's own field. The chain that follows runs on the target's client, so a wake-on-use the game performs
		// happens there, where the native call happens.
		if (ItemUseTargetPolicy.RequiresAConsciousTarget(family) && !targetHealth.Conscious && !targetHealth.Sleeping)
		{
			_log.LogInformation("[ItemUse] refused: {Target} is unconscious (not asleep) and cannot {Family} an item.", target, family);
			return RefuseItemUse("refusal.patient_is_unconscious");
		}

		if (ItemUseTargetPolicy.RequiresAConsciousTarget(family) && !targetHealth.Conscious && targetHealth.Sleeping)
		{
			// Observable, because "it worked on a sleeping teammate" and "the game woke them for it" are two claims a run must be able to tell apart.
			_log.LogInformation("[ItemUse] {Target} is asleep — the {Family} proceeds (decision 270: sleep is not a refusal condition).", target, family);
		}

		if (family == ItemUseFamily.BloodDraw)
		{
			return TryDrawBlood(user, target, userData, targetData, originalItem);
		}

		var newItem = PlayerCharacterAccess.CloneItem(originalItem);
		var newTargetData = PlayerCharacterAccess.CloneCharacter(targetData);
		var destroyed = false;
		CharacterItemMsg? wornItem = null;
		List<LiquidStackMsg>? appliedDose = null;
		List<LiquidStackMsg>? drinkDose = null;

		// Where the item goes is the item's OWN data (ItemInfo.wearable /
		// desiredWearLimb / wearSlotId), read through the same seam the operator's
		// gesture asks and the classifier's wear arm asked (the same placement read,
		// asked once per site): a wearable can never be admitted and then fail to
		// resolve. The limb index comes back resolved because the character snapshot
		// encodes a worn item as -(index + 2); the game's occupancy check compares the
		// wear SLOT id, which is what makes two wearables in one slot collide even when
		// they name different limbs.
		if (family == ItemUseFamily.Wear)
		{
			if (!_wearSemantics.TryGetWearPlacement(originalItem.ItemId, out var wearLimbIndex, out var wearSlotId))
			{
				_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) resolved as a wearable but its placement could not be read.", originalItem.ItemId, originalItem.InstanceId);
				return RefuseItemUse("refusal.garment_has_no_place");
			}

			if (!RemoteWearApplication.TryCreateWornItem(_wearSemantics, wearLimbIndex, wearSlotId, newTargetData.Limbs, newTargetData.Items, originalItem, out wornItem))
			{
				_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) cannot be placed on {Target} — target limb missing/dismembered or wear slot already occupied.", originalItem.ItemId, originalItem.InstanceId, target);
				return RefuseItemUse("refusal.slot_unavailable");
			}

			newTargetData.Items.Add(wornItem);
			destroyed = true; // the acting player's local item is removed; the wire carries WornItem for the target side
			_log.LogInformation("[ItemUse] {User} wears {ItemId} (id {InstanceId}) on {Target}; slot {Slot}.", user, originalItem.ItemId, originalItem.InstanceId, target, wornItem.SlotIndex);
		}
		else if (family == ItemUseFamily.Injection)
		{
			// The classifier asks this rule FIRST on both entries, before the drink
			// rule, because the items both rules admit are the liquid containers the
			// game can also draw from a limb (saline, ringersolution, a blood bag), and
			// for those the one-shot path has always refused by name and pointed at the
			// medical operation session. The limb rules ask their own flag
			// (usableOnLimb) while this chain asks `usable`, so the order — not the data
			// — is what keeps a dual-class container on the family the gesture was made
			// for. The refusal is what keeps an INJECTABLE container's own use action
			// away from the drink measurement. A usable container whose stacks carry no
			// injectable flag (a blood bag refilled with water or a health-usable
			// liquid) still reaches the drink family, but the measurement classifies the
			// DEFINITION before running it and refuses a non-drink action unrun
			// (`done/drink-measurement-destructive-use-action.md`), so this refusal is
			// not the only thing between a destructive action and the one-shot path.
			_log.LogWarning("[ItemUse] refused: injectable/IV medicine {ItemId} (id {InstanceId}) must use the medical operation session, not the one-shot request path.",
				originalItem.ItemId, originalItem.InstanceId);
			return RefuseItemUse("refusal.injection_goes_through_the_medical_view");
		}
		else if (family == ItemUseFamily.Topical)
		{
			// Only the LIMB entry reaches this arm: the inventory use's classifier never
			// asks the topical rule (decision 246). The decision and the plan live in
			// TopicalUseBranch: the request must name the limb the wound view carried
			// (that release IS the application's native call site) and must carry the
			// dose the operator's own item delegate measured. Nothing target-side is
			// computed or saved here.
			if (!TopicalUseBranch.TryPlan(limbIndex, target, originalItem, doseMl, newItem, _log, out appliedDose))
			{
				return RefuseItemUse("refusal.topical_needs_the_wound_views_limb");
			}
		}
		else if (family == ItemUseFamily.Drink)
		{
			// The dose is the one the item's OWN use action computed on the
			// operator's client — the per-use ml is an ldc.r4 literal inside the
			// delegate that reaches WaterContainerItem.Drink (100 for a water
			// bottle, 20 for naltrexone, 5 for sleeping pills), so no table can
			// hold it and the host only caps it at what the item really carries
			// (LiquidDrainPlan mirrors the native CalculateDrain). The effect
			// belongs to the affected side: this branch commits the resource and
			// carries the drained plan to the target, which runs each liquid's own
			// onDrink delegate. Nothing target-side is computed or saved here.
			//
			// The classifier asks this family after the injection refusal on BOTH
			// entries, and on the limb entry after the topical rule; the operator's own
			// measurement asked the same classifier, so the dose and the dispatch name
			// one native call. Vanilla never needs the inner order (every topical
			// carrier is `usable=false`), but the container both entries admit — a
			// drinkable bag holding a health-usable liquid — must drink here exactly
			// when the wound view is not the entry.
			if (!LiquidDrainPlan.TryCreate(originalItem.Liquids, doseMl, out var drinkPlan))
			{
				_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) carried no dose to drink for {Target}.", originalItem.ItemId, originalItem.InstanceId, target);
				return RefuseItemUse("refusal.container_has_nothing_to_drink");
			}

			drinkDose = drinkPlan;
			CarriedItemUseTree.ApplyDrain(newItem, drinkPlan);
		}
		else if (family == ItemUseFamily.SolidFood)
		{
			// The eat belongs to the affected side: its own client runs the game's own
			// Body.UseItem → useAction against its own body and its own object of the
			// offered item, and reports what the item became. NOTHING is committed here
			// — not the item (the eater's own run writes it, and the report below
			// carries the result to its owner) and not the target's body (the game
			// writes it, with its own clamps, rolls, talker reactions and condition
			// cost) — so the host's whole part of the request is the ADMISSION: the
			// grant the eater's one outcome report is matched against, because without
			// it that report would be one member writing another member's item.
			_outcomes.Admit(target, originalItem.InstanceId, user, originalItem.ItemId);
			_log.LogInformation("[ItemUse] {User} offers {ItemId} (id {InstanceId}) to {Target} — the eat runs on the eater's own client.",
				user, originalItem.ItemId, originalItem.InstanceId, target);
			PublishUse(new PlayerItemUseResultMsg
			{
				UserSteamId = user,
				TargetSteamId = target,
				ItemInstanceId = originalItem.InstanceId,
				TargetEatsTheItem = true,
			});
			return null;
		}
		else if (family == ItemUseFamily.LimbTool)
		{
			// A limb tool has no `useAction` at all — only a `useLimbAction` — so the
			// inventory-use gesture cannot mean it, and the request must say WHICH limb:
			// the medical view's release carries the limb the operator picked, while a
			// world drag releases onto a body and names none. A request without a limb is
			// therefore refused rather than resolved to the affected side's most-injured
			// limb, which would guess at the one thing this action is about.
			if (limbIndex < 0)
			{
				_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) is a limb tool but the request named no limb — it is applied through the medical view, which carries the limb the operator picked.", originalItem.ItemId, originalItem.InstanceId);
				return RefuseItemUse("refusal.limb_tool_needs_the_medical_views_limb");
			}

			if (originalItem.ItemId == SpendFleshRebuilderLoadCommand.ToolDefinition)
			{
				return BeginRebuilder(user, target, originalItem.InstanceId, limbIndex);
			}

			// The limb tool belongs to the affected side exactly as the eat above does:
			// its own client runs the item's own useLimbAction against its own limb and
			// its own object of the offered item, so the whole limb effect — the field
			// writes, the limb component the tool turns into (SplintLimb,
			// TourniquetScript, ChilledLimb), the timed op a delegate starts
			// (medicalsuture's bleed ramp), the item condition the delegate itself
			// spends — is the game's own code on the body it lands on. NOTHING is
			// committed here: the host's whole part of the request is the ADMISSION (the
			// grant the affected side's one outcome report is matched against), because
			// without it that report would be one member writing another member's item.
			// The deleted RemoteLimbToolCatalog's transcribed numbers (condition cost,
			// per-tool body deltas, the component fields, the timed ramp) are what this
			// branch no longer carries.
			_outcomes.Admit(target, originalItem.InstanceId, user, originalItem.ItemId, limbIndex);
			_log.LogInformation("[ItemUse] {User} uses {ItemId} (id {InstanceId}) on {Target} — the item's own limb action runs on the affected side.",
				user, originalItem.ItemId, originalItem.InstanceId, target);
			PublishUse(new PlayerItemUseResultMsg
			{
				UserSteamId = user,
				TargetSteamId = target,
				ItemInstanceId = originalItem.InstanceId,
				TargetRunsLimbAction = true,
				LimbIndex = limbIndex,
			});
			return null;
		}
		else
		{
			_log.LogWarning("[ItemUse] refused: {ItemId} (id {InstanceId}) is not a family this {Entry} gesture carries.", originalItem.ItemId, originalItem.InstanceId, entry);
			return RefuseItemUse("refusal.cannot_be_used_this_way");
		}

		// The order is the chain's own and is load-bearing: the owner's snapshot, then the
		// target's, then the item's own record — which is why the commit is asked in two
		// halves here instead of one call (the cross-player eat, which has no target-side
		// state to write, uses the one-call entry).
		_commit.SaveOwnerSnapshot(user, originalItem.InstanceId, newItem, destroyed);
		if (appliedDose is null && drinkDose is null)
		{
			// No target state is written for either migrated family: their effect
			// runs on the affected side, and re-saving the untouched clone here
			// would only claim the host had computed something.
			_characters.SaveCharacterData(target, newTargetData);
		}

		_commit.SyncItemRecord(user, originalItem.InstanceId, newItem, destroyed, movedToTheTarget: wornItem is not null);

		// A wearable transfer moves the item into the target's ownership. For a
		// guest target the transfer table must learn the item so reconnect
		// restore and arbitration see it as the target's own carried fact.
		if (wornItem is not null)
		{
			if (target != _session.LocalSteamId)
			{
				_items.AdoptTransferredItem(target, originalItem.InstanceId, PlayerCharacterAccess.CloneItem(wornItem));
			}
			else
			{
				_commit.CommitWornItemToHost(originalItem.InstanceId, wornItem);
			}
		}

		_log.LogInformation(
			"[ItemUse] {User} used {ItemId} (id {InstanceId}) on {Target}; destroyed={Destroyed}.",
			user, originalItem.ItemId, originalItem.InstanceId, target, destroyed);

		// The migrated topical and drink families publish no host-computed body
		// state: the target applies the committed dose itself through the game's
		// own code, and neither display sink has a staleness guard, so echoing the
		// target's own pre-dose report back would fight the effect this same
		// message carries. Every other family keeps the host-applied snapshot
		// untouched.
		var targetAppliesLocally = appliedDose is not null || drinkDose is not null;
		PublishUse(new PlayerItemUseResultMsg
		{
			UserSteamId = user,
			TargetSteamId = target,
			ItemInstanceId = originalItem.InstanceId,
			ItemDestroyed = destroyed,
			ItemAfter = destroyed ? null : PlayerCharacterAccess.CloneItem(newItem),
			WornItem = wornItem,
			Health = targetAppliesLocally ? null : newTargetData.Health,
			Limbs = targetAppliesLocally ? [] : [.. newTargetData.Limbs],
			AppliedDose = appliedDose ?? [],
			DrinkDose = drinkDose ?? [],
			LimbIndex = limbIndex,
		});
		return null;
	}

	private RefusalReason? TryDrawBlood(ulong user, ulong donor, CharacterDataMsg ownerData, CharacterDataMsg donorData, CharacterItemMsg offered)
	{
		var donorHealth = donorData.Health!; // common admission requires a living target
		if (!RemoteBackpackAccessPolicy.MayOperate(hostRules.RemoteBackpackAccess, true, donorHealth.Conscious, donorHealth.Alive))
		{
			return RefuseItemUse("refusal.blood_draw_view_only");
		}

		if (!visibility.HasLineOfSight(user, donor))
		{
			return RefuseItemUse("refusal.blood_draw_out_of_sight");
		}

		if (_commit.FindAuthoritativeItem(offered.InstanceId) is not { } bag
			|| bag.Identity.DefinitionId != offered.ItemId || bag.Location.Owner.Value != user
			|| bag.Location.Kind is not (ItemLocationKind.Carried or ItemLocationKind.Contained))
		{
			return RefuseItemUse("refusal.not_carrying_the_item");
		}

		var capacity = _consumeSemantics.BloodDrawCapacity(bag.Identity.DefinitionId);
		var bloodBefore = donorHealth.BloodVolume;
		if (!BloodDrawPlan.TryBuild(bag.Data, capacity, bloodBefore, out var fill, out var bloodAfter))
		{
			return RefuseItemUse("refusal.blood_draw_unavailable");
		}

		var filled = PlayerCharacterAccess.CloneItem(offered);
		filled.Condition = fill.Condition;
		filled.Liquids = [.. fill.Liquids.Select(l => new LiquidStackMsg { LiquidId = l.LiquidId, Amount = l.Amount })];
		var ownerAfter = PlayerCharacterAccess.CloneCharacter(ownerData);
		var donorAfter = PlayerCharacterAccess.CloneCharacter(donorData);
		CarriedItemUseTree.Replace(ownerAfter.Items, bag.Identity.InstanceId, filled);
		donorAfter.Health!.BloodVolume = bloodAfter;
		var bagResult = new PlayerInteractionItem(bag.Identity, fill);

		if (!_resultAuthority.TryCommitBloodDraw(_session.LocalSteamId, user, donor, bagResult, bag.Revision, bloodAfter,
			() => _commit.SaveBloodDraw(user, donor, ownerAfter, donorAfter, bag.Identity.InstanceId, filled)))
		{
			return RefuseItemUse("refusal.blood_draw_unavailable");
		}

		_log.LogInformation("[ItemUse] blood draw {User} -> {Donor}, bag {Bag}: donor {Before:F3} -> {After:F3}.",
			user, donor, bag.Identity.InstanceId, bloodBefore, bloodAfter);
		return null;
	}

	private RefusalReason? BeginRebuilder(ulong user, ulong target, ulong itemId, int headIndex)
	{
		const string unavailable = "refusal.cannot_be_used_this_way";
		if (!visibility.HasLineOfSight(user, target) || rebuilder.Capture(user, target, itemId, headIndex) is not { } offer)
		{
			return RefuseItemUse(unavailable);
		}

		bodyChecks.CheckFleshRebuilder(user, target, headIndex, new WorldGenerationMsg
		{
			RunEpoch = offer.Generation.RunEpoch,
			LayerIndex = offer.Generation.LayerIndex,
		}, offer.PatientDeaths, effect =>
		{
			if (effect == FleshRebuilderEffect.None || !visibility.HasLineOfSight(user, target) || !rebuilder.TryCommit(offer, effect))
			{
				notifyRefused(user, target, itemId, RefuseItemUse(unavailable));
			}
		});
		return null;
	}

	/// <summary>
	/// Publish one committed use result through the kernel. The kernel is the single
	/// authority: the committed result event is broadcast through <c>KernelEnvelope</c>
	/// and the <see cref="PlayerInteractionKernelProjection"/> raises this same event
	/// on the host (BatchCommitted) and guests (BatchApplied); no legacy direct result
	/// wire remains.
	/// </summary>
	internal void PublishUse(PlayerItemUseResultMsg msg)
	{
		if (!_resultAuthority.TryRecordPlayerItemUseResult(
			_session.LocalSteamId,
			msg.UserSteamId,
			msg.TargetSteamId,
			msg.ItemInstanceId,
			msg.ItemDestroyed,
			msg.ItemAfter is null ? null : PlayerInteractionKernelCodec.FromCharacterItem(msg.ItemAfter),
			msg.WornItem is null ? null : PlayerInteractionKernelCodec.FromCharacterItem(msg.WornItem),
			msg.Health is null ? null : PlayerInteractionKernelCodec.FromCharacterHealth(msg.Health),
			[.. msg.Limbs.Select(PlayerInteractionKernelCodec.FromCharacterLimb)],
			[.. msg.AppliedDose.Select(PlayerInteractionKernelCodec.FromLiquidStack)],
			msg.LimbIndex,
			[.. msg.DrinkDose.Select(PlayerInteractionKernelCodec.FromLiquidStack)],
			msg.TargetEatsTheItem,
			msg.TargetRunsLimbAction,
			msg.BecameLimbComponent,
			out _,
			out var rejection))
		{
			_log.LogWarning("[ItemUse] kernel result rejected {User} -> {Target}: {Reason} ({Message}).",
				msg.UserSteamId, msg.TargetSteamId, rejection!.Reason, rejection.Message);
		}
	}
}
