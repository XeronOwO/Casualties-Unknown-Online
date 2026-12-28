# The seasonal starting gift is shared instead of available to every player

- Status: In progress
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
- [ ] Verify opening and pickups, overlap, late entry and recovery on real clients. Record scope and limits.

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

## Verification in progress

On build `e3ee24575` the host and first entrant had distinct pickups at one
position. After the entrant opened theirs, the remaining box kept its original
ID through Continue. The plush changed from variant 4 to 21. The character
snapshot stored 4 while the item row still held -1. Native auto-pickup ran
before the toy's first Start. Resolve the native selection before the first
item report and compare the visible variant, sound and recorded index through
recovery. Late entry still needs a live check.

On build `3d55bdd7e` the first member kept variant 13 in the visible toy,
the character snapshot and the item record through Continue. Rejoining then
lost all six carried items. During entry the guest sent four temporary native
supplies as its full inventory before applying the six saved items. The host
retired the six as absent. Hold both forms of inventory reporting through the
entry decision and restore, including early device registrations. Check the
whole carried set on the returning member.

On build `b59d087c6` the guest recovered all six item IDs and variant 8 on
Continue and rejoin. The host opened their box and received variant 16. At
late entry the first snapshot discarded an unbound local present. A subsequent
spawn bound the new ID to that same object before Unity destroyed it. The
client echoed its destruction and the host count fell from 363 to 362.
Retire unbound objects immediately from both reconciliation paths so subsequent
spawns cannot adopt them while destruction is pending.

## Acceptance

1. With multiple players present at the seasonal start area, each can open one gift and receives exactly one festive hat and one toy selected by the native random pool.
2. Opening or collecting one player's gift does not remove, block, or alter another player's gift.
3. The overlapping gifts remain individually usable and do not push players or each other through unwanted collision.
4. Repeated distribution, reconnect, and applicable restore paths neither duplicate a player's set nor omit a newly eligible player.
5. Verify synchronized world state and the actual opening/pickup flow on host and member, then record the exact build and evidence.
