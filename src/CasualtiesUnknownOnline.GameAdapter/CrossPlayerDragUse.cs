using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Choose a teammate in the world before committing to a panel or a direct use.</summary>
internal sealed class CrossPlayerDragUse(GameAdapterDomains domains)
{
	private readonly DragTargetSelection _selection = new();
	private readonly DragOpenHover _hover = new();
	private readonly DragWheelSelection _wheel = new();
	private readonly TeammateDragWheel _view = new();
	private Item? _dragSource;
	private ulong? _lastLoggedTarget;
	private ulong _chart;
	private bool _cancelled;

	internal bool IsTargetInRange => _selection.IsTargetInRange;
	internal bool Choosing => _wheel.Target != 0;
	internal bool IsNamedOnWheel(ulong id) => _wheel.Lists(id);

	internal DragWheelPhase PhaseForNativeDrag()
	{
		if (Choosing)
		{
			return DragWheelPhase.Choosing;
		}

		// A teammate's bounding box can extend over the local inventory anchor.
		// Only arbitrate a native auto-open. A miss still allows the whole hover.
		if (_hover.Pending && domains.Run.LocalBody is { } local && Camera.main is { } camera)
		{
			var centre = camera.WorldToScreenPoint(local.transform.position);
			if (_selection.PrefersTeammate(centre.x, Screen.height - centre.y))
			{
				return DragWheelPhase.Hovering;
			}
		}

		return DragWheelPhase.Idle;
	}

	private ulong? Observe(Vector2 pointer)
	{
		// The right-click menu and the drag must agree about the visible player, including a crouched or fallen body.
		_selection.BeginFrame(pointer.x, Screen.height - pointer.y);
		var remotes = domains.Entities.RemotePlayers;
		for (var i = 0; i < remotes.Count; i++)
		{
			var remote = remotes[i];
			if (!remote.IsLocal && domains.Session.IsRemoteInWorld(remote.SteamId)
				&& domains.Renderer.TryGetRemoteBodyBounds(remote.SteamId, out var area))
			{
				_selection.Consider(remote.SteamId, area.X, area.Y, (area.Right - area.Left) * 0.5f, (area.Bottom - area.Top) * 0.5f);
			}
		}

		_selection.EndFrame();
		var target = IsTargetInRange ? _selection.Target : null;
		if (target != _lastLoggedTarget)
		{
			_lastLoggedTarget = target;
			domains.Log.LogDebug("[DragUse] candidate {SteamId} among {Count} bodies under the pointer.", target, _selection.Candidates.Count);
		}

		return target;
	}

	private Dictionary<ulong, string>? _labels;

	private string Name(ulong id) => _labels != null && _labels.TryGetValue(id, out var label) ? label : "";

	private bool Available(ulong id) => id != 0 && domains.Session.IsRemoteInWorld(id)
		&& !domains.Renderer.HasLeftPlay(id) && domains.Renderer.TryGetRemoteBody(id, out var body) && body != null;

	private bool ValidSource(Item item, Body local)
	{
		if (!RemoteDragProxyQuery.IsProxy(item))
		{
			return local.DoPickupCheck(item, true);
		}

		var owner = RemoteInventoryItemId.Holder(item);
		return Available(owner) && RemoteDragProxyQuery.InstanceId(item) != 0 && !RemoteBackpackView.ReadOnlyDrag
			&& domains.RemoteBackpack.CanOperate(owner)
			&& domains.InteractionVisibility.HasLineOfSight(domains.Session.LocalSteamId, owner);
	}

	internal void UpdateWheel(Item? dragItem, bool allowHover, Vector2 pointer)
	{
		if (dragItem == null || !domains.Session.SessionActive || !domains.Session.LocalInWorld
			|| domains.Run.LocalBody is not { } local || PlayerCamera.main == null)
		{
			EndDrag();
			return;
		}

		if (_dragSource != dragItem)
		{
			EndDrag();
			_dragSource = dragItem;
		}

		if (_chart != 0)
		{
			_cancelled |= !RemoteMedicalView.IsOpen || RemoteMedicalView.TargetSteamId != _chart;
			return;
		}

		if (NativeWorldUi.BlocksInteraction || NativeWorldUi.HasPlayerPanel(PlayerCamera.main) || !local.conscious)
		{
			_cancelled |= Choosing;
			CloseWheel();
			return;
		}

		if (_cancelled)
		{
			if (Observe(pointer) == null || !IsTargetInRange)
			{
				_cancelled = false;
			}

			return;
		}

		var pos = pointer / Mathf.Max(0.01f, PlayerCamera.uiScale);
		if (Choosing)
		{
			Move(dragItem, local, pointer, pos);
			return;
		}

		if (!allowHover || Observe(pointer) is not { } target || !IsTargetInRange
			|| !domains.Renderer.TryGetRemoteBody(target, out var body) || body == null
			|| (!RemoteDragProxyQuery.IsProxy(dragItem) && RemoteBackpackView.IsOpen && RemoteBackpackView.FocusedSteamId == target)
			|| !ValidSource(dragItem, local))
		{
			_hover.Reset();
			return;
		}

		if (!_hover.Advance(target, Time.unscaledTime, pos.x, pos.y))
		{
			if (_hover.Progress < 1f)
			{
				DragTargetIndicator.Show(body, _hover.Progress);
			}

			return;
		}

		_wheel.Open(target, _selection.Candidates);
		var session = domains.Session;
		_labels = OnlineUiMemberLabel.ForRoster(session.Members.Select(m => m.SteamId).Append(session.LocalSteamId),
			id => session.TryGetMember(id, out var member) ? member.DisplayName : session.LocalDisplayName);
		var (pack, medical) = DisabledReasons(target);
		if (!_view.Show(_wheel, Name, pointer, domains.Localization.T("wheel.backpack"), domains.Localization.T("member.open_medical"),
			pack, medical, domains.Localization.T("wheel.scroll")))
		{
			CloseWheel();
			return;
		}

		if (RemoteBackpackView.IsOpen)
		{
			RemoteBackpackView.Close();
		}

		domains.DragUseCue.Clear();
		DragTargetIndicator.Show(body, 1f);
	}

	private (string Backpack, string Medical) DisabledReasons(ulong target)
	{
		if (!domains.InteractionVisibility.HasLineOfSight(domains.Session.LocalSteamId, target))
		{
			var reason = domains.Localization.T("wheel.blocked");
			return (reason, reason);
		}

		return (domains.RemoteBackpack.AllowsOpening ? "" : domains.Localization.T("wheel.denied"),
			domains.RemoteMedical.HasHealth(target) ? "" : domains.Localization.T("wheel.waiting"));
	}

	private void Move(Item item, Body local, Vector2 pointer, Vector2 position)
	{
		if (!Available(_wheel.Target) || !domains.Renderer.TryGetRemoteBodyBounds(_wheel.Target, out _) || !ValidSource(item, local))
		{
			_cancelled = true;
			CloseWheel();
			return;
		}

		if (!_view.Hit(pointer, out var hit))
		{
			CloseWheel();
			return;
		}

		var (pack, medical) = DisabledReasons(_wheel.Target);
		var enabled = hit.Part switch
		{
			DragWheelPart.Backpack => pack.Length == 0,
			DragWheelPart.Medical => medical.Length == 0,
			_ => true,
		};
		var previous = _wheel.Target;
		var panel = _wheel.Move(hit, Time.unscaledTime, position.x, position.y, enabled, Input.mouseScrollDelta.y);
		var target = _wheel.Target;
		if (!Available(target) || !domains.Renderer.TryGetRemoteBody(target, out var body) || body == null)
		{
			_cancelled = true;
			CloseWheel();
			return;
		}

		DragTargetIndicator.Show(body, 1f);
		if (target != previous)
		{
			(pack, medical) = DisabledReasons(target);
		}

		_view.Highlight(hit, _wheel, pack, medical);
		if (panel == DragWheelPart.None)
		{
			return;
		}

		var displayName = Name(target);
		CloseWheel();
		if (!domains.InteractionVisibility.HasLineOfSight(domains.Session.LocalSteamId, target))
		{
			DragUseCuePolicy.Refuse(domains, DragCueAction.OutOfSight);
			_cancelled = true;
			return;
		}

		if (panel == DragWheelPart.Medical)
		{
			if (domains.RemoteMedical.Open(target, displayName))
			{
				_chart = target;
			}
			else
			{
				_cancelled = true;
				DragUseCuePolicy.Refuse(domains, DragCueAction.Unavailable);
			}

			return;
		}

		if (!domains.RemoteBackpack.Open(target, displayName))
		{
			_cancelled = true;
			return;
		}

		RemoteBackpackView.MarkAutoOpened();
		if (PlayerCamera.main is { } camera) // Unity object — ==
		{
			// The view opened mid-drag, so the native ring-activation path that would otherwise anchor the
			// radial and rebuild the wear strip does not run: do both here, or the first while-dragging frame
			// can close the far-away ring against the 600-px rule and the wear strip keeps showing THIS
			// player's worn items on somebody else's backpack.
			if (RemoteBackpackView.FocusedBody is { } focused)
			{
				RemoteBackpackView.AnchorRadialToFocus(camera, focused);
			}

			camera.UpdateWearables();
		}

		domains.Log.LogInformation("[BackpackView] opened {SteamId} from the teammate wheel.", target);
	}

	internal bool Release(Item item)
	{
		if (_dragSource != item)
		{
			return false;
		}

		if (_cancelled || (_chart != 0 && (!RemoteMedicalView.IsOpen || RemoteMedicalView.TargetSteamId != _chart
			|| !Available(_chart) || domains.Run.LocalBody is not { } operatorBody || !ValidSource(item, operatorBody))))
		{
			EndDrag();
			return true;
		}

		if (!Choosing)
		{
			return false;
		}

		// The wheel chooses a panel only. Releasing over any segment cancels the drag.
		EndDrag();
		return true;
	}

	private void CloseWheel()
	{
		_hover.Reset();
		_wheel.Close();
		_labels = null;
		_view.Hide();
	}

	internal void EndDrag()
	{
		CloseWheel();
		_chart = 0;
		_cancelled = false;
		_dragSource = null;
		_lastLoggedTarget = null;
		_selection.Begin();
		RemoteBackpackView.ClearAutoOpened();
	}

	public bool TryUseOnDisplayed(Item? dragItem, Body? localBody)
	{
		if (dragItem == null || localBody == null) // Unity objects — ==
		{
			return false;
		}

		if (!domains.Session.SessionActive || !domains.Session.LocalInWorld)
		{
			return false;
		}

		var targetSteamId = RemoteBackpackView.FocusedSteamId;
		var camera = PlayerCamera.main;
		if (targetSteamId == 0 || targetSteamId == domains.Session.LocalSteamId || !domains.Session.IsRemoteInWorld(targetSteamId)
			|| !RemoteBackpackView.IsOpen || camera == null)
		{
			return false;
		}

		var cue = DragUseCuePolicy.ForCenter(domains, camera, dragItem);
		if (!cue.CanUse)
		{
			DragUseCuePolicy.Refuse(domains, cue.Action);
			return false;
		}

		if (!ValidSource(dragItem, localBody))
		{
			return false;
		}

		// Only drink measures a dose here. Blood draw is settled by the host from
		// the authoritative bag and donor, never by running DrawBlood on a clone.
		// Injection is refused here and topical belongs to the wound view (decision 246).
		var doseMl = 0f;
		if (cue.Action == DragCueAction.Drink)
		{
			var drinker = ResolveDrinkBody(targetSteamId);
			if (drinker == null || !RemoteDrinkUseHandler.TryMeasure(dragItem, drinker, domains.ConsumeSemantics, domains.Log, out doseMl))
			{
				DragUseCuePolicy.Refuse(domains, DragCueAction.Unavailable);
				return false;
			}
		}

		var instanceId = DragUseCuePolicy.SupplyId(dragItem);
		if (!domains.PlayerInteraction.SendUseRequest(targetSteamId, instanceId, doseMl: doseMl,
			itemOwnerSteamId: RemoteInventoryItemId.Holder(dragItem)))
		{
			return false;
		}

		domains.Log.LogInformation("[DragUse] requested {ItemId} on {Target} (instance {Instance}).",
			dragItem.id, targetSteamId, instanceId);
		return true;
	}

	/// <summary>
	/// The body a drink measurement runs against: the affected player's own render
	/// clone. Unlike the topical limb, this body is SEMANTIC — an item's use action
	/// may read it (mindwipe's item-level health gate is the vanilla instance) and
	/// only that player's own picture may answer it, so a clone that is not
	/// rendered yet refuses the gesture instead of answering the patient's facts
	/// from this client's own body.
	/// </summary>
	private Body? ResolveDrinkBody(ulong targetSteamId) =>
		domains.Renderer.TryGetRemoteBody(targetSteamId, out var body) && body != null // Unity object — ==
			? body
			: null;
}
