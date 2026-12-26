# Movement in restored worlds

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 12a

## Design

[Saves and recovery](../../design/cross-cutting/saves-and-recovery.md) in `docs/design/cross-cutting/saves-and-recovery.md`.

## Expected outcome

Build up a concentrated field of floating items with `spawncategory`. Save, fully restart the game, resume the world and move through and beyond the cluster. The guest sometimes freezes for a fraction of a second while moving. The pauses seemed to ease later and did not recur after moving down and away from the cluster. This concerns individual stalls even at a high average frame rate. Compare both peers and distinguish simulation, presentation and network delays. The separate permission loss belongs with remembered cheat grants.

## Observations on `97b841330`

Both clients reported matching generation stage markers. During entry the guest logged 207 item creations within one second, including 57 objects of 52 types in a single 16 by 16 area. This does not establish when their renderers or resources first became active. Gaps in log output are not frame times. After continuing, the guest applied 4,405 consecutive kernel revisions. The movement reports do not include frame timings. Periodic checkpoints process hundreds of duplicate item rows. One loose foliage item drew 109 position corrections over about 77 seconds. Compare movement, idle, checkpoint and sustained-use costs separately. After descent the guest bound 275 of 377 generated items, created 102 and discarded 103 local extras. Check whether this is expected reconciliation or avoidable churn. The failed sends in the departure case targeted a different peer.

## Run sheet

- [ ] Correlate the two timelines and reproduce with a disposable dense world before and after a full restart.
- [ ] Compare a cold approach from outside the camera, a second pass and travel far away. Separate visibility and asset activation, physics wakeups, garbage collection and network work. Preserve a dense test case even after the gravity change.
- [ ] Measure frame spikes and relevant work during movement. Check item visibility, interaction and persistence after the fix.
