# Give an item to another player (the push direction)

- Status: Done (2026-10-24) — every row has a verdict (batches `20261022-f`/`-g`/`-h`, and row 6 by the user's 2026-10-23
  ruling, because its residual window cannot be produced by hand); the close record is
  `docs/evidence/acceptance/give-and-placement-20261024-a.md`.
- Priority: Medium
- Category: Remote inventory / native interaction parity / new capability

## What the player asked for

"is there a way to actively put my own item into another player's backpack, e.g. drop it on the ground, open their backpack
and drag it in?" — asked 2026-10-06, right after the occupied-slot swap fix landed, and promoted the same day.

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

## Evidence

`docs/evidence/acceptance/give-and-placement-20261024-a.md`, `docs/evidence/acceptance/give-item-to-another-player-20261021-a.md`,
`docs/evidence/acceptance/give-item-to-another-player-20261022-a.md`,
`docs/evidence/acceptance/give-item-to-another-player-20261022-f.md`,
`docs/evidence/acceptance/give-item-to-another-player-20261022-g.md`,
`docs/evidence/acceptance/give-item-to-another-player-20261022-h.md`, and
`docs/evidence/selfchecks/items/remote-inventory-native-parity-acceptance-checklist.md` (§4.3). The row-by-row detail this
ticket used to carry (design steps, row table, fault sheets) is in its git history (`git log --follow -p`).
