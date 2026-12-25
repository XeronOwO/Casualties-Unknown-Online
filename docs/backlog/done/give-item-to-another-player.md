# Give an item to another player (the push direction)

- Status: Done (2026-10-24) — every row has a verdict (batches `20261022-f`/`-g`/`-h`, and row 6 by the user's 2026-10-23
  ruling, because its residual window cannot be produced by hand).
- Priority: Medium
- Category: Remote inventory / native interaction parity / new capability

## What the player asked for

Allow a player to put an item into a teammate's backpack, including by dragging an item from
the ground into the open backpack. This followed the occupied-slot swap fix on 2026-10-06.

## The gesture (the user's ruling, 2026-10-22, re-based 2026-10-23)

- The gesture starts from the giver's own backpack and uses the game's own drag (`PlayerCamera.HandleStartDragging`;
  `iteminteract` is Mouse1).
- Dragging into another player's detection range — the same 1.5-unit circle the landed drag-use gesture uses
  (`CrossPlayerDragUse.OverlapRadius`) — opens that player's backpack by itself, as the native remote backpack view.
- The detection range is read only outside the player's own UI; the displayed backpack's **centre** is the use/wear target;
  a use no longer closes the backpack (`done/give-gesture-own-ui-and-center-use.md`).
- One mutation site: the wire carries the native intent, and the viewer never mutates a proxy (decisions 217/218). A refused
  item stays with the giver (`done/placement-outcome-never-returns.md`).

## Where it lives

`docs/architecture/remote-inventory-native-parity.md` holds the intent vocabulary and the `TransferToBody` row;
`done/remote-inventory-native-parity-rework.md` is the rework this extends; `done/remote-backpack-access-policy.md` is the
host policy that gates the gesture; `done/local-item-into-remote-display.md` is the refusal that stood in for it;
`done/cross-player-drag-use-feedback.md` is the cue that must name the same target.

## Verification

See the [inventory parity checklist](../../evidence/selfchecks/items/remote-inventory-native-parity-acceptance-checklist.md) (
4.3). The row-by-row detail
ticket used to carry (design steps, row table, fault sheets) is in its git history (`git log --follow -p`).

## Verification by build

- **2026-10-21, build `c9769177d`**. Repeat with `container-read`. Cases — 1 failed, 1 passed.
  - Failed — The receiver's bag refuses the item by weight, on the RECEIVER's own client, with the native feedback and an observable line. The receiver's `plasticbag` (`container-read`/`canhold-probe`: `maxWeightPerItem 3.501 g`, holding 0 g) refuses the member's 4 g `toolbox`. The receiver logs `Restore: toolbox (id guest-item-2) does not fit plasticbag(Clone) — refused by the container's own rule, not loaded.` and `[PlayerInteraction] … falling back to a slot.` and `placed … in local slot 2`. `item=local1`, `castIndex=2`, `castSlot=0`, `castItem=plasticbag`, `castItemProxy=false`, `castItemOwner=0`, `viewOpen=false`, `focusSet=false`, `castIsContainer=true`, `castContentsBefore=0 → castContentsAfter=1`, `calls=none`.: the bandage (`guest-item-4`) is inside the member's own `plasticbag` (`guest-item-3`), slot 0, `parentType=plasticbag`, slot -1.
- **2026-10-22, build `0632310af`**. Repeat with `give-probe`. Cases — 1 passed. The receiver's `plasticbag` (`id host-item-283`, slot 0) refuses the member's `toolbox` (`id guest-item-2`): `Restore: toolbox (id guest-item-2) does not fit plasticbag(Clone) — refused by the container's own rule, not loaded.` then `[PlayerInteraction] … falling back to a slot.` then `placed toolbox (id guest-item-2) in local slot 1.`.
- **2026-10-22, build `0a0fb1712`**. Repeat with `body-place`, `item-provide`. Cases — 5 passed, 1 failed, 1 unverified.
  - Passed — Drag into the receiver's range; the backpack opens with no other key pressed.
  - Passed — Release inside the range with a usable item: used on the receiver, backpack closes.
  - Passed — Drag across two players; the last-entered range is the target for both the backpack and the use.
  - Passed — The same release onto the giver's OWN backpack: the native local move. **deny:** the ring stays on the giver's own body.
  - Failed — Cursor inside the target's range, on their body: the cue names that player.
  - Unverified — Cursor on the displayed backpack: no use label.
- **2026-10-22, build `1f4d3ca54`**. Repeat with `body-place`, `item-provide`. Cases — 2 passed. Its zoom: the label `Use on <the receiver's name>` (the receiver's display name) is drawn beside the cursor, over the opened backpack. Reads `{"showing":true,"target":"host"}` in the same moment, and places the pointer at game `(587,393)` against the receiver's clone at `(588,392)` — inside the 1.5-unit range.
  - Passed — Cursor on the displayed backpack: no use label.
- **2026-10-22, build `fb782e5c`**. Cases — 2 passed, 1 unverified. The refused give: release of the `toolbox` on the receiver's `plasticbag` (a container whose own rules refuse it). The giver saw one line naming the container's reason (`[RemoteIntent] refused GiveToBody: toolbox does not fit container plasticbag by the container's own rules.`), the item stayed on the giver's body, and no transfer or row was written on either side. The substituted destination: release on the receiver's occupied slot 1. The receiver answered `slot 2`, the host recorded the ANSWERED slot (its snapshot for the receiver: `host-item-292:bandage@2`), and the receiver's own client placed it there (`placed bandage (id host-item-292) in local slot 2`) — host row and receiver tree agree.
  - Unverified — The residual: a receiver body that changes between its placement answer and the transfer ends with the item back with the giver.
- **2026-10-24, review of October 22 checks**. No drag was repeated on `7b02e9d3`. The October 22 checks covered placement on a slot, in a container and on refusal. The interval between reply and transfer could not be targeted manually. Its treatment was accepted by decision and supported by the behaviour test.
