using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Previews a local release. Never measures a dose, changes custody or runs an item action.</summary>
internal sealed class DragUseCueTracker(GameAdapterDomains domains) : IDragUseCueState
{
	private DragUseCue _cue;

	public bool Showing => _cue.Showing;
	public DragCueAction Action => _cue.Action;
	public ulong TargetSteamId => _cue.TargetSteamId;

	internal void Update(Item? dragItem, List<RaycastResult> uiCasts)
	{
		Clear();
		var camera = PlayerCamera.main;
		if (dragItem == null || camera == null || !RemoteBackpackView.IsOpen) // Unity objects
		{
			return;
		}

		// A modal may have swallowed the release, leaving a stale item with the bind up.
		if (!DragUseCuePolicy.CanPreview(domains.Session.SessionActive && domains.Session.LocalInWorld,
			!RemoteDragProxyQuery.IsProxy(dragItem), Input.GetKey(KeyBinds.GetBind("iteminteract")), GiveGestureModePolicy.Read(camera)))
		{
			return;
		}

		var owner = RemoteBackpackView.FocusedSteamId;
		if (owner == 0 || owner == domains.Session.LocalSteamId)
		{
			return;
		}

		// The first overlapping slot wins even when its graphic extends inside the use circle.
		if (DragGiveTargetResolver.Resolve(dragItem, camera, uiCasts) is { } slot)
		{
			if (slot.OwnerSteamId == owner)
			{
				_cue = DragUseCuePolicy.Decide(owner, RemoteBackpackView.IsReadOnly,
					OperationTrace.IdOf(dragItem) != 0 && (slot.TargetItemInstanceId != 0 || slot.TargetSlotIndex >= 0),
					slot.TargetItemInstanceId != 0 ? DragCueAction.Store : DragCueAction.Give);
			}

			return;
		}

		if (!DragUseCenter.IsUnderPointer(camera))
		{
			return;
		}

		var family = LocalUseItemEligibility.FamilyOf(dragItem, ItemUseEntry.Inventory, domains.LimbUseSemantics,
			domains.ConsumeSemantics, domains.WearSemantics, domains.SolidFoodSemantics);
		var medical = family == ItemUseFamily.None && LocalUseItemEligibility.IsMedicalLimbUseItem(
			dragItem, domains.LimbUseSemantics, domains.SolidFoodSemantics);
		_cue = DragUseCuePolicy.Decide(owner, RemoteBackpackView.IsReadOnly, OperationTrace.IdOf(dragItem) != 0,
			DragUseCuePolicy.Center(family, dragItem.condition, medical));

		// Native hover treats every usable item as a local use. It resets both fields on the next drag frame.
		if (Action is DragCueAction.ReadOnly or DragCueAction.Unbound or DragCueAction.Unavailable or DragCueAction.Medical)
		{
			camera.radialCircle.color = new Color(0f, 0f, 0f, 0.66f);
			camera.radialText.text = Locale.GetOther("inventory");
		}
	}

	internal void Clear() => _cue = DragUseCue.Hidden;
}
