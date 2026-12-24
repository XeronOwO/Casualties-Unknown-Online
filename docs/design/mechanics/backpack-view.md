# Backpack view: another player's pack on your screen

Opening a teammate's backpack, looking inside it, and closing it.

## What the player does

Right-clicks a teammate or holds a dragged item over them for a quarter second to open their backpack on their own screen, looks through the pack's
contents — the body's slots and any container inside it — and closes it by the same means or by walking away. The player
expects to see exactly what that teammate carries, live, without touching it unless the host's rules allow a hand-over.

## What the game itself does

The displayed pack is the game's own inventory view, rebuilt from the viewed body's state: the slots the body carries and
the contents of any container it holds. The items shown are VIEWS of the teammate's items, not the viewer's.

In `reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:2098-2108`, `HandleTradeMenu` places the local ring halfway
between the body and screen centre when both coordinates are more than 20 world units from the layer boundaries.
At or within 20 units of any edge the ring centres on screen (`flag ? 0.5f : 1f`). A trade overrides both positions.
The game docks the ring, keeps `radialOpen = true` and shows the container and its close button in place of the ring
when a bag opens (`:2046,2104-2106`). `OpenCraftScreen` returns while `this.tradeMenu.activeSelf` (`:192-198`).

## Rules and states

- The view is read-only unless the host's rule allows remote manipulation; a view-only pack accepts neither a give nor a
  take, and the gesture is refused on the viewer's own client before anything is sent.
- The pack follows its owner: when the owner drops or moves an item, the viewer's pack changes with it, because every
  client holds the owner's state as state, not as a copy taken when the pack opened.
- **A standing item is never reachable by a local gesture, and an OPEN container is always reachable.**
  `GameAdapter/Patches/DoPickupCheckPatch.cs` draws the same line for every entrance: "a standing item object is never reachable
  by a local gesture. This is the one gate the pickup, the ground wear and the recipe probe all pass through, so the rule lives
  here — the disabled collider keeps such an object out of the queries anyway, and this makes the refusal the rule rather than
  an accident of the prefab"; and "taking an item out of the OPEN container is always feasible — the player explicitly opened
  its UI (they stand right next to it)", because the distance and line-of-sight check against the item's world position (inside
  the ground container) "otherwise refuses the takeout".
- A pack that closes because the owner left the world or died closes the operations that belonged to it.
- Outside trade the teammate's ring follows their body within the viewport through the close animation. The container
  panel adjusts independently to keep its header and slots reachable. Reopening the local inventory restores native positioning.
- During trade either player's inventory stays docked, including while the game tests a slot under the pointer.
  Changing the viewed player closes the previous bag and refreshes the wearable buttons. Losing access closes the
  teammate's bag even while the trader keeps the ring open.
- The viewer can [give into the pack](give-and-take.md) outside trade. During trade the first actionable hit wins.
  A teammate's slot cannot receive the viewer's item, even when empty. A trader in front of it still accepts the
  native gesture, including an authorized [R12 handover](remote-inventory-entries.md#what-the-game-itself-does) from the teammate's pack.

## Refusals

| Condition | The player reads |
|---|---|
| the host rule forbids remote inventory manipulation | the refusal names the rule |
| the pack is view-only | the gesture is refused before the wire |
| the item has no identity | the gesture is refused before the wire |
| the pack's owner left the world | the pack closes and the operation is abandoned |
| the viewer drags a local item onto a teammate's slot, wearable or bag panel during trade | `cue.unavailable` on hover and one `Deny` on release. Both inventories stay unchanged. |

## Who judges

The pack's contents are the owner's state, owned by the host's kernel and projected to every client. A hand-over
attempted from the pack is a request the host validates; a refusal reaches the viewer, not the owner.

## What travels

The owner's inventory state, live, as part of the character data every client holds. A give or a take travels as a
request naming the item, the owner and the destination.

## What the player sees and hears

The pack appears where the game's own inventory view appears, with the game's own slot layout and item icons; the items it
shows change as the owner's inventory changes, with no stale copy.
Opening the trader and clicking a carried bag each play one local `UISoundType.Click` (`PlayerCamera.cs:1603-1604,1631-1642`).
The bag's `PlayBackpackSound()` (`:3074-3077`) is separate. Closing the bag restores the docked ring and leaves trade open.

## Records

`../../architecture/surfaces.md` (inventory give/take row), decisions 155 and 263. Accepted:
`../../backlog/done/remote-backpack-access-policy.md`, `done/local-item-into-remote-display.md`,
`done/tab-backpack-open-close-immediately.md`. [The two-client nested-bag check](../items/container.md#viewing-a-teammates-nested-bag)
covers a supported empty inner bag. [The top-edge check](../items/container.md#top-edge-reachability)
verified that the panel and the ring stay reachable when the ring has to move inward.
The [anchor rule](../../../src/CasualtiesUnknownOnline.GameAdapter/Patches/PlayerCameraHandleTradeMenuPatch.cs)
uses `trading || (!focused && (radialOpen || !closing))` to select the native position.
Hover and release share [`BlockedTradeSlot`](../../../src/CasualtiesUnknownOnline.GameAdapter/DragGiveTargetResolver.cs).

[Teammate focus during trade](../../backlog/done/remote-inventory-actions.md#trade-and-layer-edges) keeps the ring docked.
Both players can inspect and mark the displayed bag. Revoking access closes it and restores the viewer's wearables.

With no drag in progress, the native `toggleinventory` binding closed the ring, cleared teammate
focus and removed the nested panel and slots for both viewers at the center and top edge. See the
[input readings](../../backlog/done/retail-multiplayer-audit.md#inventory-controls).

## Gaps

- The remote panel still needs coverage at the other viewport edges and extreme UI sizes.
- Opening by key and closing while dragging still need separate readings.
