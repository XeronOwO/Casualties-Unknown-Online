using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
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
		if (domains.DragUse.Choosing || dragItem == null || camera == null || !domains.Session.SessionActive || !domains.Session.LocalInWorld) // Unity objects
		{
			return;
		}

		// A modal may have swallowed the release, leaving a stale item with the bind up.
		var held = Input.GetKey(KeyBinds.GetBind("iteminteract"));
		var local = !RemoteDragProxyQuery.IsProxy(dragItem);
		if (!local && held && !RemoteBackpackView.IsOpen && DragGiveTargetResolver.ResolveTake(dragItem, camera, uiCasts) is { } take)
		{
			if (domains.Session.IsRemoteInWorld(take.OwnerSteamId) && take.Receiver != null)
			{
				var cue = DragUseCuePolicy.ForGive(domains, RemoteDragProxyQuery.InstanceId(dragItem), take, preview: true);
				_cue = DragUseCuePolicy.Preview(cue, camera.body, take.Receiver);
				ResetCenter(camera);
			}
			return;
		}

		if (local && held && DragGiveTargetResolver.BlockedRemoteSlot(camera, uiCasts))
		{
			_cue = new DragUseCue(DragCueAction.Unavailable, RemoteBackpackView.FocusedSteamId);
			ResetCenter(camera);
			return;
		}

		if (!local && held && RemoteBackpackView.IsOpen && GiveGestureModePolicy.Read(camera) == GiveGestureMode.DisplayedBackpack
			&& DragUseCuePolicy.DifferentBackpack(RemoteDragProxyQuery.OwnerSteamId(dragItem), RemoteBackpackView.FocusedSteamId))
		{
			if (DragGiveTargetResolver.Resolve(dragItem, camera, uiCasts) != null)
			{
				_cue = new DragUseCue(DragCueAction.Unavailable, RemoteBackpackView.FocusedSteamId);
				ResetCenter(camera);
			}
			else if (DragUseCenter.IsUnderPointer(camera))
			{
				_cue = DragUseCuePolicy.ForCenter(domains, camera, dragItem);
				if (!_cue.CanUse)
				{
					ResetCenter(camera);
				}
			}

			return;
		}

		if (!RemoteBackpackView.IsOpen || !DragUseCuePolicy.CanPreview(true, local, held, GiveGestureModePolicy.Read(camera)))
		{
			return;
		}

		var owner = RemoteBackpackView.FocusedSteamId;
		if (owner == 0 || owner == domains.Session.LocalSteamId || !domains.Session.IsRemoteInWorld(owner))
		{
			return;
		}

		// The first overlapping slot wins even when its graphic extends inside the use circle.
		if (DragGiveTargetResolver.Resolve(dragItem, camera, uiCasts) is { } slot)
		{
			var give = DragUseCuePolicy.ForGive(domains, OperationTrace.IdOf(dragItem), slot, preview: true);
			_cue = DragUseCuePolicy.Preview(give, camera.body, dragItem);
			ResetCenter(camera);
			return;
		}

		if (!DragUseCenter.IsUnderPointer(camera))
		{
			return;
		}

		_cue = DragUseCuePolicy.Preview(DragUseCuePolicy.ForCenter(domains, camera, dragItem), camera.body, dragItem);
		if (!_cue.CanUse)
		{
			ResetCenter(camera);
		}
	}

	// Native hover advertises a local use even underneath a container panel. It resets both fields next frame.
	private static void ResetCenter(PlayerCamera camera)
	{
		camera.radialCircle.color = new Color(0f, 0f, 0f, 0.66f);
		camera.radialText.text = Locale.GetOther("inventory");
	}

	internal void Clear() => _cue = DragUseCue.Hidden;
}
