# Retail multiplayer audit

- Status: In progress
- Priority: High
- Category: Native parity and multiplayer verification

## Scope and evidence

The installed Steam build on December 15 is `27388784`. Its `Assembly-CSharp.dll` SHA-256 is
`5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`.
Recheck the install before a new run. Preserve native controls, shared-world ownership and each
player's own input and body judgments. Group compatible checks and identify both client builds.
The [previous sweep](../done/1.0-regression-sweep.md#december-15-repeat-and-recovery) combined three builds.

## Work and acceptance

- [ ] Compare native interactions, items, medical effects, environmental events and quest outcomes
  with the retail game. Start with successful lockpicking, the exact object opened on each client,
  adjacent objects and restore. The old case passed with progress 0.948 and the crate still at 2,000 health.
- [ ] Check reconnects, repeated layer changes, resource growth and stale events. Trace the 275 late
  packets in the [Steam test](../done/1.0-transport-handover-identity.md#steam-and-ip-on-build-27388784),
  distinguishing duplicate presentation from repeated effects. Keep same-lobby handshakes working.
- [ ] Exercise concurrent item operations, nested containers, trade, death, treatment and departures.
  Compare item IDs and owners on reconnect, including a third member where needed.
- [ ] Review menus, native frames, scaling, focus, mouse gestures, command completion and Chinese text.
  Check screenshots, drafts, scrolling, empty Enter and input after modal dismissal.
- [ ] Audit ownership across the adapter, kernel and Mod API. Track the four engineering tasks in
  the [backlog](../README.md#todo). Keep optional gameplay and Together compatibility low priority.
- [ ] Measure frame costs, allocations, reflection, network traffic and high object counts. Use the
  same workload for before and after readings. Look for avoidable setup and wait costs in acceptance.
- [ ] Verify the solution, package and install identity. Run compatible IP groups from one build,
  including crash recovery and two-member cases. Record failures, retests, coverage gaps and the
  separate Steam invitation path. Keep release ZIP evidence distinct from the acceptance build.

## Session boundary

The packet receiver admitted bidirectional frames without a lobby and repopulated cleared traffic
and peer timestamps. The registry-wide regression failed before the receive guard. Sixteen focused
network and lifecycle tests passed after the guard. A Steam repeat remains open.

## Openables

The IP control on `fb0d4d1a5` used build `27388784` on both clients. In `retail-audit-20261215-lock-c`
the host reached native progress 1 with zero pain and zero remaining health. Its crate disappeared.
The same runtime identity on the guest, displaced six units, still had 2,000 health after eight seconds.
Both clients had zero case errors. The live lookup used a point collider and the restore reduced identity
to a cell centre. E1 now carries the generation and exact building identity. Check both opener directions,
the surviving same-cell sibling, the original generated mount after Continue and concurrent drop ownership.

`retail-audit-20261215-pair-a` on `0bb78e4a2` and game `27388784` passed `lockpick`, `role-clearing`
and `late-join` in 117.9 s of suite time. Both openers reached 1 with zero pain. Both scenes lost only the
first creation, kept its same-cell sibling at 2,000 and then lost the sibling after the guest's own turn.
Case warning/error counts (host, guest) were (0/0, 0/0), (3/0, 0/0), (3/0, 2/0). The test entered
`Openable.OnUse` directly and drove the native hand with virtual input. It did not exercise pointer targeting.

## Repeated entity snapshots

On the same pair, eight one-entry snapshots of an existing crate grew the guest's scene cleanup list from
2 to 10 in 24.194 ms while there was still one matching object. The allocation counter returned zero even
for the old allocating path, so it is unavailable on this runtime. Recheck the count, exact identity and
elapsed time on the same probe. Replaying a spent spike returns `AlreadyInState` before effects run.
Expected duplicates go to debug logging. Missing targets and unapplied states remain visible.

## Three-client UI and restore

`retail-audit-20261215-ui-a` ran `0bb78e4a2` on three isolated copies of `27388784` over IP.
All seven cases passed in 249.3 s. `settings-page`, `console-completion`, `worlds-page`,
`host-rule-toggles` and `two-member-private-chat` recorded 0/0 warnings/errors on the host and
first member. `run-settings` recorded 3/0 and 1/0. `two-member-continue` recorded 6/0, 15/0
and 16/0 on the host, member and second member. Their own bandages retained swatches 3, 5 and 7.
The host saw two distinct owners with one item each and zero orphans. A new line while reading
history moved the offset from 246 to 270, left one unread and preserved the draft. Returning to
the latest line cleared the unread count. An offline recipient left the unsent draft intact with no echo.
Frames showed the settings rows and Chinese descriptions beside literal selector values.
All three managed clients closed. The pre-existing save and settings hashes matched after exit.
