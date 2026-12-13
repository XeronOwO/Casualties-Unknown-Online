using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The while-dragging frame of the remote backpack view. The game's own
/// <c>HandleWhileDragging</c> body RUNS for the remote view: its hover
/// feedback, cursor, drag-image motion and radial state are the native ones, and
/// the mutations it makes — the liquid drain tick and the <c>favourited</c> field
/// store — are captured by the while-dragging window instead of mutating a display
/// proxy. A proxy the window cannot bracket (no authoritative identity, or another
/// item's bracket) keeps the native body running for its feedback while the
/// mutation seams refuse the calls: the drain tick is skipped and reported
/// (<c>RemoteDragLiquidDrainPatch</c>), and the favourite store is put back and
/// reported here, so no path mutates a proxy.
///
/// Two things stay CUO's, because that body reads the LOCAL scene. The radial menu
/// is anchored to the focused clone instead of the local body (the game anchors it
/// to the body, which is what made a remote view look broken). And the favourite
/// toggle is the one mutation the game expresses as a FIELD write with no call
/// behind it (<c>PlayerCamera.cs:1747</c>), so this patch reads the frame's own
/// candidate buttons before the native body and compares them after: the native
/// condition still decides whether a store happens, and CUO turns the store it
/// observes into the LOCAL player's own mark on that item (user ruling
/// 2026-10-11) instead of an action on the owner's item.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleWhileDragging")]
internal static class PlayerCameraHandleWhileDraggingPatch
{
	private static bool Prefix(PlayerCamera __instance, List<RaycastResult> uiCasts, out FavouriteFrameState __state)
	{
		__state = default;

		// The CLOSING ring keeps its anchor for its own shrink animation: the game animates `radialMenu` down over a few frames and re-anchors it to the
		// LOCAL body as soon as nothing holds it, so a remote view that stopped anchoring on close teleported the ring from the teammate to the player and
		// then shrank it there (user's report, 2026-10-25: "closing the other player's backpack makes the ring jump to me before it closes").
		if (RemoteBackpackView.IsOpen && RemoteBackpackView.FocusedBody is { } focused)
		{
			if (Camera.main == null) // Unity object — ==
			{
				// The native body dereferences the main camera (PlayerCamera.cs:1774);
				// a frame without one cannot run it.
				return false;
			}

			AnchorRadialToTheFocusedClone(__instance, focused);
			// The native Overlaps check uses the ring's anchored position.
			__state = SnapshotFavourites(uiCasts);
			__state.BracketOpened = OpenWhileDraggingWindow(__instance);
			return true;
		}

		if (__instance.radialOpen)
		{
			// A quick second Tab opens the local ring before the remote shrink animation has finished.
			RemoteBackpackView.EndCloseAnchor();
			__instance.radialCircle.enabled = true;
		}
		else if (RemoteBackpackView.ClosingBody is { } closing)
		{
			AnchorRadialToTheFocusedClone(__instance, closing);

			// The shrink is finished once the ring has reached its closed scale: from that point the game owns the anchor again, and the flag is cleared
			// WITHOUT a clock (the view is also exercised by unit tests, where any Unity call throws).
			if (__instance.radialMenu != null && __instance.radialMenu.localScale.x <= PlayerCamera.inventoryUseLeniency * 0.5f) // Unity object — ==
			{
				RemoteBackpackView.EndCloseAnchor();
			}
		}

		__state = SnapshotFavourites(uiCasts);
		return true;
	}

	/// <summary>
	/// The frame's own mutations become intents here, BEFORE the bracket closes. A
	/// finalizer runs even when the native body threw, so a field store the body
	/// already made is never left on a display proxy and never silently lost — which
	/// is why the comparison is not a postfix.
	/// </summary>
	private static void Finalizer(FavouriteFrameState __state)
	{
		ApplyFavouriteStores(__state);
		if (__state.BracketOpened)
		{
			PatchBridge.Impl?.EmitRemoteWhileDraggingFrame(RemoteDragIntentWindow.Current.Close());
		}
	}

	/// <summary>
	/// The items of the frame's overlapping inventory buttons, with the
	/// <c>favourited</c> value each one carries before the native body runs. The
	/// native store writes the item of the first inventory button that overlaps the
	/// raycasts (<c>PlayerCamera.cs:1736-1747</c>), so those buttons are exactly the
	/// candidates; the same button reached twice by the raycast list is one candidate.
	///
	/// The walk is deliberately NOT gated on the view being open: the focus can already
	/// be cleared for a frame while the game still shows the container window it opened
	/// (<c>PlayerCamera.HandleRadialMenu</c> closes that window only once the ring has
	/// shrunk), and a store the native body makes on a proxy child in that state has to
	/// be put back like any other. A local item's flip is left alone below, so local
	/// play is unaffected by the wider snapshot.
	/// </summary>
	private static FavouriteFrameState SnapshotFavourites(List<RaycastResult> uiCasts)
	{
		List<FavouriteCandidate>? candidates = null;
		foreach (var raycastResult in uiCasts)
		{
			var button = raycastResult.gameObject.GetComponent<InvButton>();
			if (button == null || !button.Overlaps(uiCasts)) // Unity object — ==; the native gate (PlayerCamera.cs:1736)
			{
				continue;
			}

			var item = button.GetItem();
			if (item == null || (candidates is not null && Contains(candidates, item))) // Unity object — ==
			{
				continue;
			}

			(candidates ??= []).Add(new FavouriteCandidate(item, item.favourited, item.colorSwatch));
		}

		return new FavouriteFrameState(candidates);
	}

	/// <summary>
	/// The frame's favourite stores. On a display proxy the native store is the
	/// LOCAL player's mark (user ruling 2026-10-11: the mark is this player's own,
	/// so the owner's item is never what it changes): the proxy's field is put back
	/// to the value the frame started with — no path may mutate a display proxy —
	/// the mark is toggled in this client's own set, and the overlay writes that
	/// value back onto the proxy, which is what makes the star flip in this frame.
	/// A proxy without an authoritative instance id is refused with one line,
	/// exactly like the drain seam: a mark is keyed by that id. A store on a LOCAL
	/// item is left alone — that is the native local gesture, unchanged by the
	/// remote view being open.
	/// </summary>
	private static void ApplyFavouriteStores(FavouriteFrameState state)
	{
		if (state.Candidates is null)
		{
			return;
		}

		var localInventoryChanged = false;
		foreach (var candidate in state.Candidates)
		{
			var item = candidate.Item;
			if (item == null || item.favourited == candidate.Favourited) // Unity object — ==
			{
				continue;
			}

			if (!RemoteDragProxyQuery.IsProxy(item))
			{
				var localBody = PlayerCamera.main != null ? PlayerCamera.main.body : null;
				localInventoryChanged |= localBody != null && item.GetComponentInParent<Body>() == localBody;
				continue;
			}

			item.favourited = candidate.Favourited;
			// The 1.0.2 auto-colour option writes the swatch in the same
			// gesture. Keep the owner's swatch while the viewer's star changes.
			item.colorSwatch = candidate.ColorSwatch;
			if (RemoteBackpackView.ReadOnlyDrag || RemoteBackpackView.IsReadOnly)
			{
				// A view-only pack takes no gesture, not even this local mark: the star must
				// not flip where nothing may be operated. The proxy's own field is already
				// back to the value the frame started with.
				continue;
			}

			var itemId = RemoteDragProxyQuery.InstanceId(item);
			if (itemId == 0)
			{
				PatchBridge.Impl?.ReportProxyNotOperable(item, "the favourite toggle");
				continue;
			}

			var owner = RemoteDragProxyQuery.OwnerSteamId(item);
			var marked = LocalFavouriteMarkStore.Current.Toggle(itemId, owner, item.id);
			// The overlay writes the answer back onto the proxy (the star flips in this
			// frame) and can carry no note here: the toggle just decided this item's mark
			// from the same question the overlay asks, so there is nothing to follow and
			// nothing stale to drop.
			FavouriteMarkOverlay.Apply(item, itemId, owner, out _);
			PatchBridge.Impl?.ReportLocalFavouriteMark(item, owner, marked);
		}

		if (localInventoryChanged)
		{
			PatchBridge.Impl?.OnInventoryChanged();
		}
	}

	private static bool Contains(List<FavouriteCandidate> candidates, Item item)
	{
		foreach (var candidate in candidates)
		{
			if (candidate.Item == item) // Unity object — ==
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Open the while-dragging bracket for this frame when the dragged item is a
	/// display proxy with an authoritative identity — the same resolution the release
	/// window uses, and for the same reason: a proxy without an identity can never
	/// name an item to replay, and its calls must still not run on the proxy. A LOCAL
	/// item dragged while the remote view is open is not bracketed: nothing it does
	/// would be a remote intent.
	/// </summary>
	private static bool OpenWhileDraggingWindow(PlayerCamera camera)
	{
		var dragItem = camera.dragItem;
		if (dragItem == null || dragItem.GetComponent<RemoteCloneRender>() == null) // Unity objects — ==
		{
			return false;
		}

		var itemId = RemoteDragProxyQuery.InstanceId(dragItem);
		var owner = RemoteDragProxyQuery.OwnerSteamId(dragItem);
		if (itemId == 0 || owner == 0)
		{
			return false;
		}

		RemoteDragIntentWindow.Current.OpenWhileDragging(itemId, owner);
		return true;
	}

	/// <summary>
	/// The game anchors the radial menu to the local body; with a remote backpack
	/// open the ring belongs to the focused clone, so the menu follows that clone's
	/// screen position within the viewport. The native body still paints the use/wear circle.
	/// </summary>
	private static void AnchorRadialToTheFocusedClone(PlayerCamera camera, Body focused) =>
		RemoteBackpackView.AnchorRadialToFocus(camera, focused);

	/// <summary>The item and the two values the native favourite gesture may write.</summary>
	private readonly record struct FavouriteCandidate(Item Item, bool Favourited, int ColorSwatch);

	/// <summary>The frame's favourite candidates, plus whether this patch opened the frame's bracket.</summary>
	private struct FavouriteFrameState(List<FavouriteCandidate>? candidates)
	{
		internal List<FavouriteCandidate>? Candidates { get; } = candidates;

		internal bool BracketOpened { get; set; }
	}
}
