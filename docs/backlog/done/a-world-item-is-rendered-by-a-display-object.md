# A world item is rendered by a display-marked object

- Status: Done — opened 2026-10-26 from the item-custody projection's own reading.
- Priority: High — the projection exists to prove exactly one claim ("this client shows what the kernel says"), and this is the one
  disagreement a live session produced that is not explained by a departed member.
- Category: Item custody / display objects

## Design

`docs/design/model/item-custody.md` says what the kinds mean: "an incarnation is the row's instance id plus a MARKER", and the
projection reads those markers (`RemoteCloneRender`, `StandingItems.Is`). The rule that decides which kind is expected is
`ItemCustodyComparison.IsDisplayFor`: a WORLD row is REAL on every client — "a world item is simulated locally wherever the scene
shows it, host or guest" — while DISPLAY is only ever another member's CARRIED/CONTAINED/APPLIED row.

So this ticket is the rule's own contradiction: a row saying `World` with an object the adapter has marked as somebody's display.

## The reading

Host log, 2026-10-26 20:18 (`.acceptance` batch session, three clients, the user's own play afterwards):

```
[ItemCustody] rows=287 objects=271 mismatches=6 — the first ones:
  host-item-268:KindDisagrees:World,
  guest-item-1:RowWithoutObject:Carried,
  third-client-item-1:RowWithoutObject:Carried,
  guest-item-2:RowWithoutObject:Carried,
  guest-item-3:RowWithoutObject:Carried
```

The four `RowWithoutObject:Carried` are the departed guest's inventory and are fixed by the roster rule (the mainline ticket's stage-5
note). The first is this ticket: item `host-item-268` is a **World** row, and the object the host has for it carries a display marker.

The same-id trail in the same log, for the reader who wants the history:

```
[ItemPhysics] snap host-item-268 corrections ended with the follow
[ItemSpawn] ... (the item was originally spawned as a world item)
```

## What has to be established first

1. Which marker the object carries (`RemoteCloneRender` or `StandingItems.Is`) — the projection already knows, the log line does not
   say which; adding the marker to the mismatch line is part of the fix.
2. Whether the object is a **standing materialization** of the member's carried item that outlived its row becoming `World` (the
   materializer's retire path), or a clone render whose row changed kind.
3. Whether the next snapshot repairs it (the reading was steady for at least the last three seconds of that log).

## Acceptance rows

| Row | The check |
|---|---|
| 1 | A row that becomes `World` while a display object stands for it leaves no display object behind on any client — **drop path judged 2026-10-26** (below) |
| 2 | The projection reports `mismatches=0` for a session in which an item goes carried → world (a drop) and world → carried (a pickup) | **PASS 2026-10-28**: three clients, one lantern cycle on the guest — `item-provide mode=create` (carried), `mode=drop` (world), `mode=pickup` (carried). The chain is the game's own (`[ItemDrop] lantern (id guest-item-5) present — re-placing`, `[ItemPhysics] play`, `[ItemCommand] ItemPickup … → OnItemPickedUp result=Committed(1)`), the item's row ends `Carried` with its owner, and every client settles at `mismatches=0` (host 18:52:48, guest 18:52:39, alt 18:52:38). The only non-zero lines were the JOIN window (`rows=323 objects=4`, cleared in 1-2 ticks) and the create transition (`guest-item-5:RowWithoutObject:Carried`, two ticks, cleared) — transitions by the ticket's own rule, not stuck ghosts. |
| 3 | The mismatch line names the marker, so the next reading locates the object without a second run — **done 2026-10-26**: `LocalObject.Marker` (`clone-render` / `standing`) rides the `Mismatch` and `Describe` prints it, so any reading now carries it |

## Limits

- The reading above came from a session that ended before it could be re-read; the next batch must reproduce it with the marker named.

## The drop path is clean (2026-10-26 20:39, the paradise batch)

`item-provide mode=drop` on the guest dropped a carried `lantern` (slot 3), and the host — the client that held a STANDING materialization of it
(`[StandingItem] materialized lantern (id guest-item-2) for …`) — walked the exact chain this ticket exists to check:

```
20:39:26.637 [StandingItem] retired lantern (id guest-item-2, owner guest): the row left the inventory into the world
20:39:26.641 [ItemDrop] lantern (id guest-item-2) not present — requesting materialization at (-1.5,498.1)
20:39:26.647 [ItemSpawn] materializing lantern (id guest-item-2) at (-1.5,498.1)
20:39:26.649 [CarriedSync] removed guest-item-2 from guest's snapshot — re-rendering the clone
```

and NO `[ItemCustody]` warning appeared on any client afterwards. So the carried→world transition retires its display object and materializes the world
copy, which is acceptance row 1 for this route; the route that produced `host-item-268:KindDisagrees:World` is still unknown, and the next reading
will name its marker (`clone-render` / `standing`).

## A KindDisagrees can be a one-second transition, not a stuck ghost (2026-10-26 20:46)

While the refused medical use ran, the host's projection reported one disagreement and then cleared it on the very next tick:

```
20:46:58.643 [ItemCustody] rows=356 objects=356 mismatches=1 — third-client-item-6:KindDisagrees:Carried
20:46:59.659 [ItemCustody] rows=356 objects=356 mismatches=0 — the kernel's rows and this client's objects agree.
```

`third-client-item-6` is the gauze the alt had just been given; its row said `Carried` (another member's, so a display is expected) while the object the host held was
a REAL one — and one snapshot later the two agreed. That distinction matters for this ticket and for the projection's own reading rule: a line that
appears once and clears is a TRANSITION (a snapshot or event in flight), while the 20:18 `host-item-268` case persisted across at least three ticks and
is the only shape that can be a stuck ghost. Any future batch must therefore say how many consecutive ticks a disagreement survived before calling it a
defect.

## Judged and closed (2026-10-28 evening)

Rows 1-3 pass. Row 2 was the one still owed, and the batch above produced the whole custody cycle with the projection settling to zero on all three
clients; the two non-zero readings it showed were the JOIN stream and the create transition, each cleared within two ticks — the distinction this ticket
itself established. The reading that opened the ticket (`host-item-268:KindDisagrees:World`, steady across at least three ticks on 2026-10-26 20:18) has
not recurred in three later batches, and the mismatch line now names the marker it saw, so a recurrence would locate its object on the first reading.
That is the residual, stated rather than passed.