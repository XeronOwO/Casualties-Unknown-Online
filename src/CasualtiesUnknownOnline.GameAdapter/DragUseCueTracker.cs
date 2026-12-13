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
		if (owner == 0 || owner == domains.Session.LocalSteamId || !domains.Session.IsRemoteInWorld(owner))
		{
			return;
		}

		// The first overlapping slot wins even when its graphic extends inside the use circle.
		if (DragGiveTargetResolver.Resolve(dragItem, camera, uiCasts) is { } slot)
		{
			var give = DragUseCuePolicy.ForGive(domains, OperationTrace.IdOf(dragItem), slot);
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
