# The seasonal starting gift is shared instead of available to every player

- Status: Done
- Priority: High
- Category: Multiplayer / starting supplies / native seasonal content
- Source: Owner feedback, 2026-12-27

## Player outcome

At the seasonal start area, every player should be able to open one native gift and receive one festive hat and one randomly selected toy. A nearby player's gift must not consume or block another player's chance to receive the same set.

## Scope

Extend the native seasonal gift behavior to multiplayer so each eligible player has one independently usable gift. Preserve the game's gift-opening interaction, hat behavior, and random toy selection. Use the established co-located, pickup-safe stacking approach where it fits, so multiple gifts do not create avoidable collision problems or obstruct one another.

Keep distribution authoritative and idempotent across the relevant join, spawn, restore, and retry paths. Do not grant duplicate sets when a delivery is repeated, and do not leave any eligible player without a gift.

## Player journey

A player entering a seasonal world finds the familiar wrapped gift at the starting
area. Use the ordinary interaction without a command, claim menu or extra confirmation.
A teammate can do the same, even at the same spot, without either person's gift
knocking the other away. Each opening gives one hat and one native random toy. Someone
joining later while the start is still available has the same opportunity. Rejoining
or loading a save preserves what was already opened and what is still there. Outside
the native event, entering a world does not create a gift.

## Run sheet

- [x] Identify the native event, gift, rewards and eligibility and the existing starting supply behavior.
- [x] Implement host distribution, interaction, persistence and recovery with focused regressions.
- [x] Verify opening and pickups, overlap, late entry and recovery on real clients. Record scope and limits.

## Design

The current design reference is [docs/design/game/items.md](../../design/game/items.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

### Distribution

The holiday branch of native starting-area generation places one present and
one tree. Keep the tree and use that present as the first pickup. The host
records the site and one allocation per verified character owner. Each entrant
on the starting layer sees only their own uncollected box at the same spot.
Freeze it like a starting chip and hide other copies from both rendering and
hit tests. The host checks the claimant. Once collected it is an ordinary item
that can be dropped or given away. Opening still uses the native hat and random
plush actions. A save keeps both outstanding allocations and completed claims.
Normal loot and commands cannot establish a site.

## Findings and fixes

On build `e3ee24575` the host and first entrant had distinct pickups at one
position. After the entrant opened theirs, the remaining box kept its original
ID through Continue. The plush changed from variant 4 to 21. The character
snapshot stored 4 while the item row still held -1. Native auto-pickup ran
before the toy's first Start. The first report now initializes the native choice and the live check
compares the selected sprite, clip and recorded index through recovery.

On build `3d55bdd7e` the first member kept variant 13 in the visible toy,
the character snapshot and the item record through Continue. Rejoining then
lost all six carried items. During entry the guest sent four temporary native
supplies as its full inventory before applying the six saved items. The host
retired the six as absent. Both forms of inventory reporting now wait for the entry decision and
restore, including early device registrations.

On build `b59d087c6` the guest recovered all six item IDs and variant 8 on
Continue and rejoin. The host opened their box and received variant 16. At
late entry the first snapshot discarded an unbound local present. A subsequent
spawn bound the new ID to that same object before Unity destroyed it. The
client echoed its destruction and the host count fell from 363 to 362.
Both reconciliation paths now immediately deactivate unbound objects so
subsequent spawns cannot adopt them while destruction is pending.

## Acceptance

1. With multiple players present at the seasonal start area, each can open one gift and receives exactly one festive hat and one toy selected by the native random pool.
2. Opening or collecting one player's gift does not remove, block, or alter another player's gift.
3. The overlapping gifts remain individually usable and do not push players or each other through unwanted collision.
4. Repeated distribution, reconnect, and applicable restore paths neither duplicate a player's set nor omit a newly eligible player.
5. Verify synchronized world state and the actual opening/pickup flow on host and member, then record the exact build and evidence.

## Verification and scope check

Passed on 2026-12-28 using the owned Direct IP scenario
`two-member-seasonal-gifts`. The installed 58 files matched
`0.1.0+a02e77b9c27e1267b07ccd9ce33c0faaddbfc367`. All three processes
loaded that build and verified 377 patch targets. The native holiday was active.

- The host and first member each saw one distinct pickup among two frozen,
  co-located boxes. Render and hit-test eligibility matched on each client.
  Opening the member's box left the host's original ID and collider intact.
- Continue preserved the unopened box. The first member kept the same six
  carried IDs, including the hat and variant 14 plush, through Continue and
  a separate disconnect and rejoin. The host opened the remaining box and
  received one hat and variant 19.
- A third player joined after both boxes were gone. Their client discarded
  the unbound native copy and materialized the new item. Only this player
  could see and select it. Opening yielded one hat and variant 4. All three
  views ended with zero boxes, one hat and one plush per person. Each sprite
  and sound selection agreed with the stored index. Temporary custody
  differences during entry settled to zero on each client.
- The full inventory fix passed 8,453 functional tests and 948 repository
  checks. The final cleanup change passed 1,164 focused tests and all 949
  repository checks. The solution built without warnings or errors and
  format verification passed.

Repeat with a fresh owned run of that scenario during the native holiday.
The case uses native pickup and use methods in process. It checks object
state and selected audio clips, not physical input, subjective audio or
Steam lobbies. The two extra clients reported unavailable Steam initialization
and used Direct IP. Off-season absence was covered by the site prerequisite
and ordinary-present tests, with no live clock change. No packaging was needed.
