using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Turns one closed drag bracket into wire intents. The window already decided
/// what the native branch did; this class owns the wire shape, the observability
/// of every refused or unclassified gesture, and the send. A release that produced
/// neither an intent nor a refusal is the unclassified case — a native gesture CUO
/// has never seen must be visible, never a silent no-op — while the classified
/// native no-ops (R1, R7, R14) are not reported as unknown gestures.
///
/// A while-dragging frame has no unclassified case: it is one frame of a
/// continuous gesture, and a frame the player was not draining on is simply a
/// frame. Its refusals are reported once per dragged item, because the same tick
/// repeats sixty times a second and a repeated refusal must not become sixty lines.
/// </summary>
internal sealed class RemoteDragIntentDispatcher(GameAdapterDomains domains)
{
	private readonly HashSet<string> _reportedFrameRefusals = [];
	private ulong _reportedFrameItemId;

	internal ulong LocalSteamId => domains.Session.LocalSteamId;

	internal void ReportUnresolved(Item? dragItem)
	{
		RemoteBackpackView.EndProxyDrag();
		domains.BackpackNotice.Show(domains.Localization.T("remote_backpack.not_synced"));
		domains.Log.LogWarning("[RemoteIntent] refused the release of {Item}: the source or destination no longer has a valid proxy identity.",
			dragItem != null ? dragItem.id : "null"); // Unity object — ==
	}

	/// <summary>The host decides custody for both world and carried items. Never pick up an item as an intermediate step.</summary>
	internal bool ReportCrossPlayerRelease(Item dragItem, DragGiveTarget target)
	{
		var local = domains.Session.LocalSteamId;
		var owner = target.Reverse ? RemoteDragProxyQuery.OwnerSteamId(dragItem) : RemoteBackpackView.FocusedSteamId;
		var camera = PlayerCamera.main;
		if (!domains.Session.SessionActive || !domains.Session.LocalInWorld || RemoteBackpackView.IsOpen == target.Reverse
			|| owner == local || !domains.Session.IsRemoteInWorld(owner) || camera == null || camera.body == null)
		{
			return false;
		}

		var itemId = target.Reverse ? RemoteDragProxyQuery.InstanceId(dragItem) : OperationTrace.IdOf(dragItem);
		var cue = DragUseCuePolicy.ForGive(domains, itemId, target, preview: true);
		if (!cue.CanGive)
		{
			DragUseCuePolicy.Refuse(domains, cue.Action);
			return false;
		}

		if (target.Reverse ? target.Receiver == null || !camera.body.DoPickupCheck(target.Receiver, false)
			: !camera.body.DoPickupCheck(dragItem, false))
		{
			return false;
		}

		if (cue.PairKind is not null)
		{
			return ReportPair(camera.body, dragItem, target, cue, itemId);
		}

		return Send(new RemoteDragIntent
		{
			Kind = RemoteInventoryIntentKind.GiveToBody,
			ItemInstanceId = itemId,
			TargetBodySteamId = owner,
			TargetSlotIndex = target.TargetSlotIndex,
			TargetContainerInstanceId = target.ContainerId,
			TargetItemInstanceId = target.OccupantId,
		}, local);
	}

	private bool ReportPair(Body body, Item source, DragGiveTarget target, DragUseCue cue, ulong sourceId)
	{
		var receiver = target.Receiver;
		var localItem = target.Reverse ? receiver : source;
		if (receiver == null || localItem == null || localItem.GetComponentInParent<Body>() != body)
		{
			DragUseCuePolicy.Refuse(domains, DragCueAction.Unavailable);
			return false;
		}

		var localId = domains.CarriedInventoryReporter.EnsureRegistered(localItem, domains.ItemKernel);
		var remoteId = target.Reverse ? sourceId : target.OccupantId;
		if (PairIntent(cue, LocalSteamId, localId, remoteId, target.Reverse) is not { } pair)
		{
			DragUseCuePolicy.Refuse(domains, DragCueAction.Unbound);
			return false;
		}

		return pair.Intent.Kind == RemoteInventoryIntentKind.TransferLiquid
			? RemoteLiquidTransferPanel.Open(receiver, source, pair.Owner, pair.Intent)
			: Send(pair.Intent, pair.Owner);
	}

	internal static (ulong Owner, RemoteDragIntent Intent)? PairIntent(DragUseCue cue, ulong local, ulong localId, ulong remoteId, bool reverse)
	{
		var remote = cue.TargetSteamId;
		if (cue.PairKind is not { } kind || local == 0 || remote == 0 || local == remote
			|| localId == 0 || remoteId == 0 || localId == remoteId)
		{
			return null;
		}

		var to = reverse ? localId : remoteId;
		var container = kind == RemoteInventoryIntentKind.MoveContainerChildren;
		var intent = new RemoteDragIntent(kind, reverse ? remoteId : localId, container ? to : 0, -1, reverse ? local : remote, -1)
		{
			TargetItemInstanceId = container ? 0 : to,
		};
		return (reverse ? remote : local, intent);
	}

	internal void ReportGestureNotCarried(string gesture) =>
		domains.Log.LogInformation("[RemoteIntent] refused {Gesture} — that intent arrives in a later stage; no proxy was mutated.", gesture);

	/// <summary>
	/// A native mutation on a display proxy that no bracket took: the call is skipped
	/// and the proxy stays untouched. The caller rate-limits it per dragged proxy,
	/// because a continuous call would otherwise write one line per frame.
	/// </summary>
	internal void ReportProxyNotOperable(Item item, string what) =>
		domains.Log.LogInformation("[RemoteIntent] refused {What} on {Item}: that display proxy is not the item this client is operating (no authoritative identity, or no open bracket) — the native call was skipped, no proxy was mutated.",
			what, item.id);

	internal void Emit(RemoteDragOutcome outcome)
	{
		foreach (var refusal in outcome.Refusals)
		{
			domains.Log.LogInformation("[RemoteIntent] refused {Refusal} — the native call was skipped, no proxy was mutated (item {Item}, owner {Owner}).",
				refusal, outcome.DraggedItemId, outcome.OwnerSteamId);
		}

		// The double-Tab release closes the remote view BEFORE it releases, so the flag
		// captured at pickup is what survives to this point. Either way a view-only pack
		// produces no intent: the host would refuse it, and the actor is told here.
		var readOnly = RemoteBackpackView.ReadOnlyDrag || RemoteBackpackView.IsReadOnly;
		RemoteBackpackView.EndProxyDrag();
		if (readOnly)
		{
			domains.Log.LogInformation("[RemoteIntent] refused the release of item {Item} (owner {Owner}): the remote backpack is view only under host rule RemoteBackpackAccess=unconscious_or_dead, so no intent was sent.",
				outcome.DraggedItemId, outcome.OwnerSteamId);
			domains.BackpackNotice.Show(domains.Localization.T("remote_backpack.gesture_refused"));
			return;
		}

		if (outcome.OwnerSteamId == 0 || outcome.DraggedItemId == 0)
		{
			// The refusals above are the only "why" this release has, so they are
			// logged before the window is discarded.
			domains.Log.LogWarning("[RemoteIntent] discarded a closed release window: item {Item} has no resolvable owner.",
				outcome.DraggedItemId);
			return;
		}

		if (outcome.IsUnclassified)
		{
			domains.Log.LogInformation("[RemoteIntent] the release of item {Item} (owner {Owner}) produced no intent — unclassified native gesture.",
				outcome.DraggedItemId, outcome.OwnerSteamId);
		}

		foreach (var intent in outcome.Intents)
		{
			Send(intent, outcome);
		}
	}

	/// <summary>
	/// One closed while-dragging frame — a single frame of the native
	/// while-dragging body. The bracket only opens for a display proxy with a
	/// resolved identity, so there is nothing to discard and nothing to classify.
	/// </summary>
	internal void EmitWhileDraggingFrame(RemoteDragOutcome outcome)
	{
		if (RemoteBackpackView.ReadOnlyDrag || RemoteBackpackView.IsReadOnly)
		{
			// A continuous tick arrives every frame; the notice's own repeat window keeps
			// this to one line, and no intent leaves the client.
			domains.BackpackNotice.Show(domains.Localization.T("remote_backpack.gesture_refused"));
			return;
		}

		ReportFrameRefusalsOnce(outcome);
		if (outcome.OwnerSteamId == 0 || outcome.DraggedItemId == 0)
		{
			return;
		}

		foreach (var intent in outcome.Intents)
		{
			Send(intent, outcome);
		}
	}

	private void Send(RemoteDragIntent intent, RemoteDragOutcome outcome) => Send(intent, outcome.OwnerSteamId);
	internal static bool NeedsInventoryReport(RemoteDragIntent intent, ulong owner, ulong local, bool dropPending) =>
		!dropPending && !intent.Kind.IsContinuousGesture() && local != 0 && owner != 0 && intent.TargetBodySteamId != 0
		&& owner != intent.TargetBodySteamId && (owner == local || intent.TargetBodySteamId == local);

	/// <summary>
	/// One intent on the wire, from its owner. The window carries the owner for the drag-classified intents, and
	/// the release seam passes its own for the give direction — where the item belongs to the ACTOR rather than to
	/// the player the gesture pointed at.
	/// </summary>
	private bool Send(RemoteDragIntent intent, ulong ownerSteamId)
	{
		var msg = new RemoteInventoryIntentMsg
		{
			Kind = intent.Kind,
			OwnerSteamId = ownerSteamId,
			ItemInstanceId = intent.ItemInstanceId,
			TargetContainerInstanceId = intent.TargetContainerInstanceId,
			TargetSlotIndex = intent.TargetSlotIndex,
			TargetBodySteamId = intent.TargetBodySteamId,
			TargetLimbIndex = intent.TargetLimbIndex,
			Amount = intent.Amount,
			TargetItemInstanceId = intent.TargetItemInstanceId,
			TargetTraderPosition = intent.TargetTraderPosition,
		};

		if (intent.Kind.IsContinuousGesture())
		{
			// The trigger frequency decides the level: this one runs every frame
			// while the gesture is held, so its happy path is a Debug line.
			domains.Log.LogDebug("[RemoteIntent] {Kind} captured for item {Item} of {Owner} (amount {Amount}).",
				msg.Kind, msg.ItemInstanceId, msg.OwnerSteamId, msg.Amount);
		}
		else
		{
			domains.Log.LogInformation("[RemoteIntent] {Kind} captured for item {Item} of {Owner} (container {Container}, slot {Slot}, body {Body}, limb {Limb}, target item {TargetItem}, trader {Trader}).",
				msg.Kind, msg.ItemInstanceId, msg.OwnerSteamId, msg.TargetContainerInstanceId, msg.TargetSlotIndex, msg.TargetBodySteamId, msg.TargetLimbIndex, msg.TargetItemInstanceId, msg.TargetTraderPosition is { } trader ? $"({trader.X}, {trader.Y})" : "none");
		}

		// A pickup registers custody before the next character snapshot contains the item. The host
		// validates both inventories, so send our current one on the same reliable channel first.
		if (NeedsInventoryReport(intent, ownerSteamId, LocalSteamId, domains.ItemWorldSync.HasPendingDropReport))
		{
			domains.CharacterDataSync.ReportInventoryChanged(domains.Run.LocalBody);
		}

		return domains.PlayerInteraction.SendRemoteInventoryIntent(msg);
	}

	/// <summary>
	/// The while-dragging bracket runs every frame, so the same refusal would be
	/// written sixty times a second. Each distinct refusal is reported once per
	/// dragged proxy — the rate limit the release path gets for free from being a
	/// one-shot gesture.
	/// </summary>
	private void ReportFrameRefusalsOnce(RemoteDragOutcome outcome)
	{
		if (outcome.DraggedItemId != _reportedFrameItemId)
		{
			_reportedFrameItemId = outcome.DraggedItemId;
			_reportedFrameRefusals.Clear();
		}

		foreach (var refusal in outcome.Refusals)
		{
			if (!_reportedFrameRefusals.Add(refusal))
			{
				continue;
			}

			domains.Log.LogInformation("[RemoteIntent] refused {Refusal} — the native call was skipped, no proxy was mutated (item {Item}, owner {Owner}).",
				refusal, outcome.DraggedItemId, outcome.OwnerSteamId);
		}
	}
}
