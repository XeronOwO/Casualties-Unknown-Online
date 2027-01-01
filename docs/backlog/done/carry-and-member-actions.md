# Member actions

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 16, 29, 30, 31

## Design

Use the player's backpack to inspect and transfer items. The world menu
should lead to it without offering a second, item-specific way to take
something. When a player is riding, show a single clearly bounded
dismount control that fits its label. A passenger who loses consciousness
cannot choose to get off. The rescuer still controls the carry. Recovery
restores voluntary release without requiring a second pickup. On either
client the passenger travels with the carrier through walking and jumping,
including an unconscious body and its limbs.

See [`docs/design/mechanics/carry.md`](../../design/mechanics/carry.md).

## Run sheet

- [x] **29** — Remove the dedicated take-item action from the right-click player menu. Use the backpack for removing items. Audit equivalent shortcuts for duplicated actions while preserving access to the inventory.

- [x] **16** — Remove the redundant outer frame or centre the dismount control within it. Check the actual on-screen result with different name lengths and both languages.

- [x] **30, 31** — An unconscious passenger cannot voluntarily dismount. Enforce this in the displayed action and at execution. Preserve rescue and valid forced releases. On a moving guest carrying an unconscious host, eliminate visible lag and correction snaps. Compare awake and unconscious bodies, both role directions, recovery and dismount.

### Log findings

Case 31 has independent render evidence. One guest frame separated
rider and mount by 2.5 world units. Five others left limbs 3.44 to
5.31 units behind the pinned root. Check the actual limb transforms
alongside the published root, both when jumping and at steady speed.

## Verification

- Before the fix an unconscious host could end the ride. The guest's
  end-of-frame torso offset differed from the transmitted shape by up to
  0.748 world units over a 99-frame walk with a turn. The interpolated
  root and the exact limb positions represented different times.
- The first two-client Direct IP build on `42d98eee1` (plugin, adapter
  and runtime SHA-256 prefixes `7B120FE6C421`, `C4A4F687AEBB` and
  `B8E5E7957335`) showed one backpack, medical and drop action each
  on the carrier. The backpack opened, and `remote-backpack-nested`
  passed. With short and long names in English and Chinese, the measured
  button centres matched their frames after layout. Both passengers lost
  the control on knockout and used it after recovery. Over 94 guest and
  54 host frames the maximum limb offset error was below 0.000001.
- A slow render allowed extra walking after a scripted step. The step
  now checks travel on physics ticks. The forced-sleep case exposed a
  second race. Sleep can arrive before a new health snapshot. The menu
  and the host now consult the body stream for rescue and active riding.
- Final deployment on the same base (`00E0D6A2FDCE`, `A697F80CA1D6`,
  `5721B115789E`, 61 files verified per client, 390 patches) passed
  `direct-body-carry` and `rider-sleep`. Both roles walked, turned and
  jumped carrying an unconscious rider. The guest measured 28 exact
  frames and the host 26, both below 0.000001 maximum error. Stale stop
  requests left the rider attached. Recovery, voluntary release,
  death, disconnect, sleep and the rescue of a medicated rider passed.
  These runs used two clients and did not measure a third observer.
- Release solution build, 1,126 focused tests, 1,010 normative checks
  and solution format verification passed. Repeat the three cases above
  with a Direct IP pair. For the layout check, vary the carrier name
  while riding and compare the rendered horizontal centres.
