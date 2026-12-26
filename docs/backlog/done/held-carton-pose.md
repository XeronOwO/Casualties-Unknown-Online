# Held cardboard boxes

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 3

## Design

[Item custody](../../design/model/item-custody.md) in `docs/design/model/item-custody.md`.

## Expected outcome

On the guest view a held box appears below and ahead of the character. Follow both a purchase that goes straight into a hand and a box picked up after opening an airdrop. Check the shared handling path and other sources of the same item.

## Reproduction and correction

After either pickup, the native slot owns both position and rotation until the
item leaves it. Dropped items must resume world motion immediately. The guest
log on `97b841330` shows a first motion update for the same item 6 ms after
purchase delivery to a hand and 30 ms after a pickup into slot 5. Picking the
item up leaves it in the identity index. The first update could therefore set
world coordinates on the attached object before the regular follow loop rejected
it. Its new local offset then rotated with the limb.

A fresh two-client control on `dbaf666a3-dirty` kept a directly equipped box
centered in both views. On the same build, buying a box and replaying a late
move through the normal receive event moved the item and sprite from zero to
4.472 units away from the hand. Physics stayed disabled. The first move now
checks the same standalone world item rule as the regular loop and discards
the stale target before writing position, rotation or velocity. This covers
carried, worn and nested items regardless of type or source.

## Run sheet

- [x] Compare the holder and observer views for both sources, facing either way while moving.
- [x] Check changes of hand, dropping and picking the box up again without displacing free boxes.

## Verification on 2026-12-26

The solution built cleanly and 779 focused item, inventory, trade and contract tests passed.
Both clients loaded `0.1.0+bac4f58df7b2ee81e7d15934bcf6a41b7587b557-dirty`
with 369 verified patch targets. The foliage and pain cream controls passed
`held-item-pose`. A first carton run stopped after the return from the airdrop
because the virtual pointer aimed while the camera was still catching up.
The fixture now waits for the camera to frame the walker.

Run `carton-pickup` with a fresh owned IP pair and `CUO_BODY_DETAIL=1` to
review both perspectives. The fixture supplies trader stock and credit and sets
the generated drop capsule's loot before triggering its native opening result.
It skips the keypad puzzle, uses native pickup and swap calls and replays a
delayed first move through the guest's receive event.

- **Purchase passed.** The host fulfilled the guest purchase. The box went
  straight into hand 0. The delayed update left its position and sprite center
  at the slot, the local rotation at 270 degrees and simulation disabled.
- **Airdrop passed.** The other box entered slot 5 with the same zero offsets
  after the late move. It then transferred to a hand.
- **Both sources passed.** The guest and host showed a box in the moving
  hand in both directions. All eight close-ups agreed with the slot and
  sprite readings. Both sides followed the swap to hand 1, saw a free dynamic
  object after release and showed the same box back in hand 0 after pickup.
  The carton case took 17.2 seconds. Neither client logged errors. The host
  had no warnings. The guest reported one empty registration after the
  fixture cleared its inventory.
