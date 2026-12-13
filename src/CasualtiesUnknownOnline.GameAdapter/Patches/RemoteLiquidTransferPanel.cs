using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The native picker outlives the release bracket. Pin its proxies by identity, not just by Unity reference.</summary>
internal sealed class RemoteLiquidTransferPanel : MonoBehaviour
{
	private ulong _source;
	private ulong _target;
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

		PlayerCamera.main.StartLiquidTransfer(target.GetComponent<WaterContainerItem>(), source.GetComponent<WaterContainerItem>());
		var picker = LiquidTransfer.instance;
		if (picker == null) // Unity object — ==
		{
			return;
		}

		var marker = picker.gameObject.AddComponent<RemoteLiquidTransferPanel>();
		marker._source = from;
		marker._target = to;
		marker._owner = owner;
	}

	private bool Matches(WaterContainerItem water, ulong id)
	{
		if (!RemoteDragProxyQuery.IsProxy(water))
		{
			return false;
		}

		var item = water.GetComponent<Item>();
		return RemoteDragProxyQuery.InstanceId(item) == id && RemoteDragProxyQuery.OwnerSteamId(item) == _owner;
	}

	private bool IsCurrent(LiquidTransfer picker) => !_finished && RemoteBackpackView.IsOpen && !RemoteBackpackView.IsReadOnly
		&& RemoteBackpackView.FocusedSteamId == _owner && Matches(picker.transferFrom, _source) && Matches(picker.transferTo, _target);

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
				return true;
			}
		}
		else if (marker.IsCurrent(picker))
		{
			marker._finished = true;
			if (RemoteDragIntentCapture.FinishLiquidTransfer(marker._source, marker._target, marker._owner, picker.ml) is { } outcome)
			{
				PatchBridge.Impl?.EmitRemoteDragIntents(outcome);
			}
		}

		Destroy(picker.gameObject);
		return false;
	}
}
