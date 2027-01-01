# Member actions

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 16, 29, 30, 31

## Design

Remove redundant item actions and keep carried bodies attached.

See [`docs/design/mechanics/carry.md`](../../design/mechanics/carry.md).

## Run sheet

- [ ] **29** — Remove the dedicated take-item action from the right-click player menu. Use the backpack for removing items. Audit equivalent shortcuts for duplicated actions while preserving access to the inventory.

- [ ] **16** — Remove the redundant outer frame or centre the dismount control within it. Check the actual on-screen result with different name lengths and both languages.

- [ ] **30, 31** — An unconscious passenger cannot voluntarily dismount. Enforce this in the displayed action and at execution. Preserve rescue and valid forced releases. On a moving guest carrying an unconscious host, eliminate visible lag and correction snaps. Compare awake and unconscious bodies, both role directions, recovery and dismount.

### Log findings

Case 31 has independent render evidence. One guest frame separated
rider and mount by 2.5 world units. Five others left limbs 3.44 to
5.31 units behind the pinned root. Check the actual limb transforms
alongside the published root, both when jumping and at steady speed.
