# Playtest log review

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cross-check both participants

## Design

Account for every warning and error in the playtest, including symptoms that went unnoticed.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

- [x] Inventory the host and guest logs by contents, session and build. Identify duplicate streams, rotations and gaps. Include Unity, loader, transport, mod and profiler diagnostics. Protect the original files and keep personal data out of the repository.
- [x] Group all warnings, errors, exceptions and fatal events by causal path and role. Reconcile occurrence totals with each source, including repeated records and multiline failures. Check surrounding events and relevant captures for actual impact.
- [x] Record a disposition for every group. Explain expected behavior, link confirmed or suspected defects to active or queued work and reopen earlier fixes where the evidence warrants it. Keep uncertain findings visible with a specific next check. Verify that nothing is left unassigned.

## Evidence and scope

Both sessions identify build `3791e917d`. Read the host's zipped
`latest.log` and the guest's plain one alongside the corresponding
BepInEx `LogOutput.log` files. CUO records span 12:04:34 to 13:58:49 on
the host and 11:59:55 to 13:58:54 on the guest on January 1, 2027. Both
end with disconnects. Compare action order across the two clocks.
All eleven available guest rotations end in December by their contents.
No other host rotation was supplied. The loader headers carry game
build metadata, not a reliable play date.

Run `pwsh -File tools/compare-playtest-logs.ps1 -CuoLog <input> -LoaderLog <input>`
per participant. Compare the severity and entire message with its
stack, consuming one copy at a time, then inspect unmatched entries at
the reported line numbers. The tool accepts a ZIP with one matching
entry and gzip rotations. It reads without extracting and prints no
message text. Check session identity separately. Synthetic cases covered
repetitions, a different logger with the same message, distinct stack
frames, a final fatal record, blank terminators and malformed headers.

| Stream | All records | Warnings | Errors | Fatal |
| --- | ---: | ---: | ---: | ---: |
| Host CUO | 209,024 | 794 | 75 | 0 |
| Host loader | 19,336 | 794 | 75 | 0 |
| Guest CUO | 433,757 | 871 | 30 | 0 |
| Guest loader | 31,223 | 872 | 30 | 0 |

All 869 host and 901 guest CUO diagnostics matched one loader record.
The guest loader had one additional search warning. Count 1,666
warnings and 105 errors after pairing, including repeated occurrences
on each machine. A single incident can still generate multiple records.

## All errors

Every error includes a null reference in `PlayerCamera.RefreshTraderInventories`.
The 75 host call paths were opening the panel (36), bargaining (21),
buying (17) and switching category (1). The 30 guest paths were opening
(14), threatening (5) and applying received stock (11). The latter escaped
through direct-IP dispatch. They are distinct from connection stalls.
The [storefront](../done/trader-shop-layout.md) and
[trader state](../in-progress/trader-session-consistency.md) records cover the
reproduction, item lookup correction and actual two-client checks.
Bargaining agreement remains open separately. Preserve full exception
stacks during the optional [line ending cleanup](../todo/session-responsiveness.md).

## All warnings

| Signal | Host | Guest | Disposition |
| --- | ---: | ---: | --- |
| Tiled sprites | 768 | 768 | Native background setup. Three bursts per peer of 256, each lasting 6 to 10 ms at internal depths 1, 9 and 9. The count matches a 16 by 16 chunk grid. Check visual seams on [layer changes](../todo/cargo-layer-lifetime.md). |
| Static body motion | 0 | 52 | 26 velocity and 26 angular velocity writes in half a second. The last pair immediately preceded an arrow pickup. Investigate the writer during [item pickup](../todo/character-inventory-order.md). |
| World drag release | 13 | 16 | The diagnostic runs before every native world gesture, including valid drops and ground container actions. All host and ten guest entries had a nearby drop start. A remaining gesture need not drop an item. No failed transaction is established by this marker. |
| Pickup denied | 2 | 3 | Distance or occlusion explains the guard. One nearby magazine had an obstructed line of sight. Check why four [barrel interactions](../todo/mini-barrel-generation.md) used distant coordinates. |
| Custody disagreement | 1 | 3 | The next sample agreed in every case, after about one second. Check transient departures and materialization with [inventory order](../todo/character-inventory-order.md). |
| Carried ammunition | 0 | 4 | Two shell retirements each followed by a snapshot addition and removal. Reopened [inventory order](../todo/character-inventory-order.md). |
| Rider pose | 0 | 6 | One root discrepancy and five limb discrepancies corroborate [case 31](../todo/carry-and-member-actions.md). |
| Bleeding | 5 | 0 | The live model and body owner differed before preservation. Opened [bleeding reconciliation](../todo/bleeding-model-agreement.md) to check lasting effects. |
| Start gate timed out | 1 | 0 | Confirms the 30-second release with one outstanding member in [case 53](../todo/party-character-readiness.md). |
| Multiple give targets | 1 | 0 | A two-body selection was refused. Tracked under [command targets](../todo/command-targets-and-give.md). |
| Missing building target | 1 | 2 | Three unresolved hits at two sites. A lamp drop followed the guest pair. Check both directions under [world combat](../todo/world-combat-replication.md). |
| Mimic replay | 0 | 7 | Repeated repair after the effect was consumed. Reopened [spent hazards](../todo/spent-trap-replay.md). |
| Consumed unstable crystal | 1 | 0 | The duplicate guard recognized a tick already applied locally. No second effect was required. |
| Turret drop rejection | 0 | 8 | One turret, four rejected duplicate items reported at two layers. The guest materialized the host's three scrap and one circuit board before removing the four local copies. Correct duplicate prevention. |
| Pod not ready | 0 | 2 | The host independently recorded one member missing on both attempts. The subsequent attempt proceeded. The proximity rule worked. |
| Old run state | 1 | 0 | A packet for an earlier run was discarded. Two further debug records describe the same guard. It protected the new run. |
| Crafting refresh | 0 | 1 | Guest loader only. The 81.1 ms search was followed by a 103.8 ms frame gap. Check first and repeat searches in [session responsiveness](../todo/session-responsiveness.md). |
| Total | 794 | 872 | No unassigned warning or error records in the supplied streams. |

## Profiling and limits

Decoded all six host and eight guest profiles. All identify the same
build. None contained error, fatal or warning markers. The joint stall
has its own [reproduction and correction](../done/stall-during-shared-play.md).
The five host slow-frame captures, four guest connection waits and
three guest gaps without managed stacks belong to
[session responsiveness](../todo/session-responsiveness.md). The absent
stacks prevent assigning a cause to the latter gaps.

The surrounding lower-severity records also revealed eight discarded
speech events near transitions and 54 summaries of repeated guest
item-position discrepancies. Follow up in the layer and inventory
tickets above. Completeness here covers the supplied warning and error
records. It does not establish that every gameplay problem emits one.
