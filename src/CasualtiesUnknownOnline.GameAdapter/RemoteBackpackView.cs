using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// The read-only native-backpack view focus. The game's own radial inventory
/// UI is hard-wired to <c>PlayerCamera.main.body</c>; to reuse that UI for a
/// remote player's inventory without hijacking the whole camera/body, the CUO
/// patches ask this static view which remote clone's slots should be rendered.
/// The focus is presentation-only: remote clones are display proxies, so the
/// native UI must never be allowed to mutate the focused clone.
/// </summary>
internal static class RemoteBackpackView
{
	private static Body? _focusedBody; // Unity object — ==
	private static Body? _closingBody; // Unity object — ==; the ring's anchor while its close animation runs

	private static ulong _focusedSteamId;
	private static string _focusedName = "";
	private static Vector2 _smoothPosition;
	private static int? _containerRefreshDueFrame;
	private static ulong _openContainerInstanceId;
	private static bool _rebindingContainer;
	private static bool _readOnly;
	private static bool _readOnlyDrag;
	private static bool _autoOpened;
	private static readonly PanelArrivals _arrivals = new();

	/// <summary>
	/// The adapter's own log sink, handed in by the coordinator. Unity's <c>Debug.Log</c> is not
	/// visible in the BepInEx log, so a trace that must be read after a run goes through here.
	/// </summary>
	internal static Action<string>? Trace { get; set; }

	internal static Body? FocusedBody
	{
		get
		{
			// Unity object — == (a scene reload destroys the clone and is null
			// in the operator).
			if (_focusedBody == null)
			{
				_focusedBody = null;
				return null;
			}

			return _focusedBody;
		}
	}

	internal static ulong FocusedSteamId => _focusedSteamId;

	internal static string FocusedName => _focusedName;

	internal static Vector2 SmoothPosition => _smoothPosition;

	internal static bool IsOpen => FocusedBody != null
		&& PlayerCamera.main != null // Unity object — ==
		&& PlayerCamera.main.radialOpen;

	/// <summary>
	/// Whether the open focus is VIEW ONLY: the host's access rule opens a conscious
	/// owner's backpack for looking but refuses every operation on it. The native
	/// inventory buttons already draw the same state (red) for an unconscious body.
	/// </summary>
	internal static bool IsReadOnly => _readOnly;

	/// <summary>
	/// The read-only state the current proxy drag started under. It outlives the
	/// focus because the double-Tab transfer closes the remote view BEFORE the release:
	/// without it a drag that began on a view-only pack could release into the local
	/// backpack as a cross-player take. Set on every proxy pickup, cleared when the drag
	/// ends or the next one starts.
	/// </summary>
	internal static bool ReadOnlyDrag => _readOnlyDrag;

	/// <summary>
	/// Whether the open view was opened by the DRAG gesture (the item entered the target's detection
	/// range), not by the player from the player panel. The drag's own release closes it unless the
	/// release gave the item away; a view the player opened is not closed by a release.
	/// </summary>
	internal static bool AutoOpened => _autoOpened;

	/// <summary>Marks the view just opened by the drag gesture (the gesture's own close rule reads it).</summary>
	internal static void MarkAutoOpened() => _autoOpened = true;

	/// <summary>
	/// Ends the drag's claim on the view. Called when the drag ends, because a give keeps the view open for
	/// the giver and a later drag must not treat that view as its own.
	/// </summary>
	internal static void ClearAutoOpened() => _autoOpened = false;

	internal static void SetReadOnly(bool readOnly) => _readOnly = readOnly;

	/// <summary>A display proxy was picked up: remember whether the view it came from was view only.</summary>
	internal static void BeginProxyDrag() => _readOnlyDrag = _readOnly;

	/// <summary>The proxy drag ended (released, refused or reset): a later gesture starts clean.</summary>
	internal static void EndProxyDrag() => _readOnlyDrag = false;

	internal static void Open(Body body, ulong steamId, string displayName, bool readOnly)
	{
		var camera = PlayerCamera.main;
		var changed = _focusedSteamId != steamId;
		if (changed)
		{
			if ((camera.tradeMenu.activeSelf && camera.containerMenu.activeSelf) || HasRemotePanel(camera))
			{
				camera.CloseContainer();
			}

			ForgetContainer();
		}

		EndCloseAnchor();
		_focusedBody = body;
		_focusedSteamId = steamId;
		_focusedName = string.IsNullOrWhiteSpace(displayName) ? $"player-{steamId:X}" : displayName;
		_smoothPosition = Camera.main != null
			? VisibleAnchor(Camera.main.WorldToScreenPoint(body.transform.position))
			: Vector2.zero;
		_readOnly = readOnly;
		_readOnlyDrag = false;
		_autoOpened = false;
		camera.radialOpen = true;
		if (changed && camera.tradeMenu.activeSelf && camera.radialMenu.gameObject.activeSelf)
		{
			// Trade keeps the ring active, so HandleRadialMenu won't rebuild its wearable buttons.
			camera.UpdateWearables();
		}
	}

	/// <summary>
	/// The body the ring must stay anchored to while it CLOSES. The game shrinks `radialMenu` over a few frames after `radialOpen` goes false and
	/// re-anchors it to the LOCAL body as soon as nothing holds it, so a remote view that stopped anchoring on close teleported the ring from the
	/// teammate to the player and shrank it there (user's report, 2026-10-25). The anchor keeps the last focused body for the shrink's duration.
	/// </summary>
	internal static Body? ClosingBody => _focusedBody == null ? _closingBody : null;

	/// <summary>The ring has finished shrinking: the game may own its anchor again.</summary>
	internal static void EndCloseAnchor() => _closingBody = null;

	internal static void Close()
	{
		// Without any remote focus this is a no-op. This method is also called
		// from the per-frame stale check and from InvButtonBodyPatch while the
		// player's OWN native radial backpack is open; if it unconditionally
		// cleared radialOpen there, a normal Tab press would open the backpack
		// and then immediately close it (the reported instant-close bug).
		if (_focusedBody == null && _focusedSteamId == 0)
		{
			return;
		}

		var closing = _focusedBody;
		var camera = PlayerCamera.main;
		var trading = camera != null && camera.tradeMenu != null && camera.tradeMenu.activeSelf;
		if (camera != null && trading && HasRemotePanel(camera))
		{
			// HandleTradeMenu forces the ring open, bypassing the normal close-on-shrink path.
			camera.CloseContainer();
		}

		// A display-proxy drag may outlive the focused view (the user closed the
		// backpack while holding an item). It is NOT cancelled here: the drag can
		// legally continue into the Tab-switch transfer path (close remote view,
		// open the local backpack, release into it). The release patch cancels
		// any proxy that is not consumed by that transfer before the native
		// release can move it into an authoritative body.
		_focusedBody = null;
		_focusedSteamId = 0;
		_focusedName = "";
		_closingBody = trading ? null : closing;
		ForgetContainer();
		_readOnly = false;
		_autoOpened = false;

		// Release the ring for a same-frame WoundViewButton. HandleTradeMenu reopens it if still trading.
		if (camera != null) // Unity object — ==
		{
			camera.radialOpen = false;
			if (trading && camera.body != null && camera.radialMenu.gameObject.activeSelf)
			{
				camera.UpdateWearables();
			}
		}
	}

	internal static void UpdateSmoothPosition(Vector2 target) =>
		_smoothPosition = VisibleAnchor(Vector2.Lerp(_smoothPosition, VisibleAnchor(target), 5f * Time.deltaTime));

	private static Vector2 VisibleAnchor(Vector2 point) => new(
		VisibleAxis(point.x, Screen.width, PlayerCamera.uiScale),
		VisibleAxis(point.y, Screen.height, PlayerCamera.uiScale));

	// InvButton.Overlaps (1.0.2) accepts a radius of 281 UI units. Keep the complete annulus reachable,
	// without snapping the centre away from a teammate when the ring already fits.
	internal static float VisibleAxis(float point, float extent, float scale)
	{
		var inset = Math.Min(extent * 0.5f, 289f * Math.Max(0f, scale));
		return Math.Max(inset, Math.Min(point, extent - inset));
	}

	/// <summary>
	/// Anchors the native radial menu to the focused clone. The game anchors the menu to the LOCAL body; with a remote
	/// backpack open the ring belongs to the clone. Shared by the while-dragging frame and the drag's automatic open, so
	/// the anchoring does not depend on which patch happened to run first on the frame the view opened — the native
	/// while-dragging body closes the ring when the menu is far from the pointer, which the stale local anchor would cause
	/// for a far target.
	///
	/// <para>
	/// The circle is NOT disabled any more (2026-10-25, user report: "dragging the flashlight to the central use area
	/// showed no circular highlight"). Disabling it hid the game's own highlight — which is `radialCircle.color`, set by
	/// `HandleWhileDragging` when the pointer is over the tagged centre (`PlayerCamera.cs:1791-1800`) — AND removed the
	/// tag from every UI raycast, so the release could never be consumed by R10 and fell through to the world drop. Both
	/// halves come back with the component enabled, and the release window turns the call R10 then makes into an intent
	/// (`RemoteDragMutationPatches`), which is where the design put the ownership. The old rationale ("a UI raycast must
	/// never reach it") was written while R10 was still suppressed; stage 3 un-suppressed R10 and this is the visual half
	/// of that change.
	/// </para>
	/// </summary>
	internal static void AnchorRadialToFocus(PlayerCamera camera, Body focused)
	{
		// InvButton.Overlaps reads this same transform between the UI raycast and HandleTradeMenu.
		// Moving a docked ring even temporarily makes hover disagree with a click on its visible slot.
		if (focused == null || Camera.main == null || camera.tradeMenu.activeSelf) // Unity objects — ==
		{
			return;
		}

		var screen = (Vector2)Camera.main.WorldToScreenPoint(focused.transform.position);
		UpdateSmoothPosition(screen);
		camera.radialMenu.transform.position = SmoothPosition;
		camera.radialCircle.enabled = true;
	}

	/// <summary>
	/// The remote clone's open container contents were re-rendered by the
	/// snapshot/event path. The native container window populates its buttons
	/// only when opened, so the next frame must rebuild them from the container's
	/// current children; deferred Unity destroys are then already processed.
	/// </summary>
	internal static void RequestOpenContainerRefresh()
	{
		if (IsOpen && PlayerCamera.main != null && PlayerCamera.main.currentContainer != null) // Unity objects — ==
		{
			_containerRefreshDueFrame ??= Time.frameCount + 1;
		}
	}

	private static void ForgetContainer()
	{
		_openContainerInstanceId = 0;
		_rebindingContainer = false;
		_containerRefreshDueFrame = null;
		_arrivals.Reset();
	}

	internal static void TrackOpenRemoteContainer(Container container)
	{
		ForgetContainer();
		var marker = container != null ? container.GetComponent<RemoteInventoryItemId>() : null;
		if (marker != null && marker.OwnerSteamId == FocusedSteamId)
		{
			_openContainerInstanceId = marker.Id;
			// OpenContainer has already populated the buttons, even for an empty bag.
			ObservePanelItems();
		}
	}

	internal static bool MatchesPanel(ulong focusedOwner, ulong trackedId, ulong owner, ulong id, bool rebinding) =>
		!rebinding && focusedOwner != 0 && focusedOwner == owner && trackedId != 0 && trackedId == id;

	// A destroyed proxy may leave its window visible for a frame while the next snapshot rebinds it.
	internal static bool HasRemotePanel(PlayerCamera camera) => camera.containerMenu.activeSelf
		&& (camera.currentContainer == null ? _openContainerInstanceId != 0 : camera.currentContainer.GetComponent<RemoteCloneRender>() != null);

	internal static bool IsPanelTarget(Container? container)
	{
		var marker = container != null ? container.GetComponent<RemoteInventoryItemId>() : null;
		return marker != null && MatchesPanel(FocusedSteamId, _openContainerInstanceId, marker.OwnerSteamId, marker.Id, _rebindingContainer);
	}

	/// <summary>
	/// A remote display-proxy container that the native window may be showing is
	/// being removed/replaced by the clone renderer. Mark the open-window refresh
	/// as pending even when the new proxy is not yet the current container, so
	/// the next frame can re-bind by the tracked instance id and repopulate.
	/// </summary>
	internal static void NotifyOpenContainerProxyRemoved(Item removedItem)
	{
		if (removedItem == null) // Unity object — ==
		{
			return;
		}

		var container = removedItem.GetComponent<Container>();
		if (container == null) // Unity object — ==
		{
			return;
		}

		var marker = removedItem.GetComponent<RemoteInventoryItemId>();
		var isTracked = _openContainerInstanceId != 0
			&& marker != null
			&& marker.Id == _openContainerInstanceId; // Unity object — ==
		var isCurrent = PlayerCamera.main != null
			&& PlayerCamera.main.currentContainer != null
			&& PlayerCamera.main.currentContainer == container; // Unity objects — ==
		var containsOpen = ContainsTrackedOpenContainer(removedItem);

		if (isTracked || isCurrent || containsOpen)
		{
			_rebindingContainer = true;
			_containerRefreshDueFrame = Time.frameCount + 1;
		}
	}

	private static bool ContainsTrackedOpenContainer(Item removedItem)
	{
		if (_openContainerInstanceId != 0)
		{
			foreach (var candidate in removedItem.GetComponentsInChildren<Container>(true))
			{
				if (candidate == null) // Unity object — ==
				{
					continue;
				}

				var marker = candidate.GetComponent<RemoteInventoryItemId>();
				if (marker != null && marker.Id == _openContainerInstanceId) // Unity object — ==
				{
					return true;
				}
			}
		}

		if (PlayerCamera.main != null && PlayerCamera.main.currentContainer != null) // Unity objects — ==
		{
			return PlayerCamera.main.currentContainer.transform.IsChildOf(removedItem.transform);
		}

		return false;
	}

	internal static void UpdatePendingContainerRefresh()
	{
		if (_containerRefreshDueFrame is not { } due || Time.frameCount < due)
		{
			return;
		}

		_containerRefreshDueFrame = null;
		var camera = PlayerCamera.main;
		var focused = FocusedBody;
		if (!IsOpen || camera == null || focused == null || !camera.containerMenu.activeSelf
			|| (camera.currentContainer != null && camera.currentContainer.GetComponent<RemoteCloneRender>() == null))
		{
			ForgetContainer();
			return;
		}

		// Unity has now destroyed the previous proxies. A same-model bag in the old slot is not this bag.
		_rebindingContainer = false;
		var container = camera.currentContainer;
		if (container == null || !IsPanelTarget(container) || !container.transform.IsChildOf(focused.transform))
		{
			container = FindTrackedRemoteContainer();
			if (container == null)
			{
				ForgetContainer();
				camera.CloseContainer();
				return;
			}

			camera.currentContainer = container;
		}

		camera.RepopulateContainer();
	}

	/// <summary>
	/// The native container window rebuilds its slot buttons from the container's
	/// children on every refresh, so a slot has no stable identity to remember. The
	/// item's authoritative instance id does: the first refresh after the window opens
	/// only records what it holds, and a later refresh that gains exactly one new id
	/// replays the native drop's slot pop (1.5x, settle at 8/s) on that id's button.
	/// More than one new id is not a landing this window caused, so it does not pop.
	/// </summary>
	internal static void ObservePanelItems()
	{
		var camera = PlayerCamera.main;
		var focused = _focusedBody;
		if (!IsOpen || camera == null || focused == null) // Unity objects — ==
		{
			return;
		}

		if (!camera.containerMenu.activeSelf || !IsPanelTarget(camera.currentContainer))
		{
			return;
		}

		Transform? arrived = null;
		foreach (var button in camera.containerUnloadButtons)
		{
			if (button == null) // Unity object — ==
			{
				continue;
			}

			var inv = button.GetComponent<InvButton>();
			var item = inv != null ? inv.refItem : null;
			if (item == null) // Unity object — ==
			{
				continue;
			}

			var marker = item.GetComponent<RemoteInventoryItemId>();
			if (marker == null || marker.OwnerSteamId != FocusedSteamId || marker.Id == 0)
			{
				continue;
			}

			if (_arrivals.Observe(marker.Id))
			{
				arrived = button.transform;
			}
		}

		var id = _arrivals.Finish();
		if (id != 0 && arrived != null)
		{
			OnlineUi.SlotPop.Play(arrived);
			Trace?.Invoke($"[SlotPop] popped item {id} in container {_openContainerInstanceId}.");
		}
	}

	// Button objects are rebuilt by the game. Compare item ids and reuse both sets across frames.
	internal sealed class PanelArrivals
	{
		private HashSet<ulong> _previous = [];
		private HashSet<ulong> _current = [];
		private bool _seeded;
		private ulong _arrival;
		private int _count;

		internal bool Observe(ulong id)
		{
			if (!_current.Add(id) || !_seeded || _previous.Contains(id))
			{
				return false;
			}

			_arrival = id;
			return ++_count == 1;
		}

		internal ulong Finish()
		{
			var result = _count == 1 ? _arrival : 0;
			(_current, _previous) = (_previous, _current);
			_current.Clear();
			_seeded = true;
			_count = 0;
			return result;
		}

		internal void Reset()
		{
			_current.Clear();
			_previous.Clear();
			_count = 0;
			_seeded = false;
		}
	}

	private static Container? FindTrackedRemoteContainer()
	{
		if (FocusedBody == null || _openContainerInstanceId == 0) // Unity object — ==
		{
			return null;
		}

		foreach (var container in FocusedBody.GetComponentsInChildren<Container>(true))
		{
			if (IsPanelTarget(container))
			{
				return container;
			}
		}

		return null;
	}

	internal static void ClearIfStale()
	{
		if (!IsOpen)
		{
			Close();
		}
	}
}
