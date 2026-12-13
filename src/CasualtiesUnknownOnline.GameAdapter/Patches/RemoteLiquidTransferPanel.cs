using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The native picker outlives the release bracket. Pin its proxies by identity, not just by Unity reference.</summary>
internal sealed class RemoteLiquidTransferPanel : MonoBehaviour
{
	private RemoteDragIntent _intent;
	private ulong _owner;
	private bool _finished;

	internal static void Capture(RemoteDragIntentCapture window, Item target, Item source)
	{
		if (!RemoteBackpackView.IsOpen || RemoteBackpackView.IsReadOnly || RemoteBackpackView.ReadOnlyDrag
			|| RemoteBackpackView.FocusedSteamId != window.OwnerSteamId || !RemoteDragProxyQuery.IsProxy(source)
			|| !RemoteDragProxyQuery.IsProxy(target) || RemoteDragProxyQuery.OwnerSteamId(source) != window.OwnerSteamId
			|| !CraftingSync.CanPour(target, source) || LiquidTransfer.instance != null || PlayerCamera.main == null) // Unity objects — ==
		{
			window.NoteClassifiedNoOp(RemoteDragNoOp.LocalUiOnly);
			return;
		}

		var from = RemoteDragProxyQuery.InstanceId(source);
		var to = RemoteDragProxyQuery.InstanceId(target);
		var owner = RemoteDragProxyQuery.OwnerSteamId(target);
		if (!window.BeginLiquidTransfer(from, to, owner, Input.GetKey(KeyBinds.GetBind("expanddesc"))))
		{
			return;
		}

		Open(target, source, owner, new RemoteDragIntent(RemoteInventoryIntentKind.TransferLiquid, from, 0, -1, 0, -1)
		{
			TargetItemInstanceId = to,
		});
	}

	internal static bool Open(Item target, Item source, ulong owner, RemoteDragIntent intent)
	{
		if (PlayerCamera.main == null || LiquidTransfer.instance != null || !CraftingSync.CanPour(target, source))
		{
			return false;
		}

		PlayerCamera.main.StartLiquidTransfer(target.GetComponent<WaterContainerItem>(), source.GetComponent<WaterContainerItem>());
		var picker = LiquidTransfer.instance;
		if (picker == null) // Unity object — ==
		{
			return false;
		}

		var marker = picker.gameObject.AddComponent<RemoteLiquidTransferPanel>();
		marker._intent = intent;
		marker._owner = owner;
		return true;
	}

	private static bool Matches(WaterContainerItem water, ulong id, ulong owner, ulong local)
	{
		if (water == null || !water.TryGetComponent<Item>(out var item) || id == 0)
		{
			return false;
		}

		return owner == local
			? !RemoteDragProxyQuery.IsProxy(item) && OperationTrace.IdOf(item) == id && item.GetComponentInParent<Body>() == PlayerCamera.main.body
			: RemoteDragProxyQuery.IsProxy(item) && RemoteDragProxyQuery.InstanceId(item) == id && RemoteDragProxyQuery.OwnerSteamId(item) == owner;
	}

	// Same-owner pours and gives use the remote ring. Taking uses the operator's own ring.
	internal static bool IsCurrentView(ulong local, ulong owner, ulong destination, ulong focus, bool open, bool readOnly) =>
		local != 0 && owner != 0 && open && !readOnly && (destination == 0
			? owner != local && focus == owner
			: owner != destination && (owner == local ? focus == destination : destination == local && focus == 0));

	private bool IsCurrent(LiquidTransfer picker)
	{
		var camera = PlayerCamera.main;
		var local = PatchBridge.Impl?.LocalSteamId ?? 0;
		var focus = RemoteBackpackView.FocusedSteamId;
		return !_finished && camera != null && camera.body != null && PatchBridge.Impl?.IsSessionActive == true
			&& IsCurrentView(local, _owner, _intent.TargetBodySteamId, focus,
				focus == 0 ? camera.radialOpen : RemoteBackpackView.IsOpen, RemoteBackpackView.IsReadOnly)
			&& Matches(picker.transferFrom, _intent.ItemInstanceId, _owner, local)
			&& Matches(picker.transferTo, _intent.TargetItemInstanceId,
				_intent.TargetBodySteamId == 0 ? _owner : _intent.TargetBodySteamId, local);
	}

	internal static bool AllowUpdate(LiquidTransfer picker)
	{
		var marker = picker.GetComponent<RemoteLiquidTransferPanel>();
		if (marker == null || marker.IsCurrent(picker)) // Unity object — ==
		{
			return true;
		}

		marker._finished = true;
		Destroy(picker.gameObject);
		return false;
	}

	internal static bool AllowFinish(LiquidTransfer picker)
	{
		var marker = picker.GetComponent<RemoteLiquidTransferPanel>();
		if (marker == null) // Unity object — ==
		{
			if (!RemoteDragProxyQuery.IsProxy(picker.transferFrom) && !RemoteDragProxyQuery.IsProxy(picker.transferTo))
			{
				if (PatchBridge.Impl?.IsInventoryItemReserved(picker.transferFrom?.GetComponent<Item>()) != true
					&& PatchBridge.Impl?.IsInventoryItemReserved(picker.transferTo?.GetComponent<Item>()) != true)
				{
					return true;
				}
			}
		}
		else if (marker.IsCurrent(picker))
		{
			marker._finished = true;
			var intent = marker._intent;
			if (RemoteDragIntentCapture.FinishLiquidTransfer(intent.ItemInstanceId, intent.TargetItemInstanceId,
				marker._owner, picker.ml, intent.TargetBodySteamId) is { } outcome)
			{
				PatchBridge.Impl?.EmitRemoteDragIntents(outcome);
			}
		}

		Destroy(picker.gameObject);
		return false;
	}
}
