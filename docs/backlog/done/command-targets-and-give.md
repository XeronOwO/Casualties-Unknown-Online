# Command targets

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 6, 33, 45

## Design

Support multiple targets, quantities, automatic placement and localized results.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Player outcome

A permitted host or member names the recipients and an item. Omitting
the count gives one to each. Giving three to two players delivers six
items. Each recipient keeps existing possessions, fills free slots, and
finds any overflow at their own feet. A full bag still receives the gift.
The sender never needs to know anyone's slot numbers. Invalid input,
lack of permission or an empty selection creates nothing. Names in
feedback follow the reader's language. Rejoining must preserve each
delivered item exactly once.

For each other command, distinguish who an action affects from a
single reference point such as a teleport destination. A multi-player
selection should work wherever the action makes sense for each match.

## Scope check

- Give, slot reads and host death counts should support several recipients.
  Delivery can fail for an individual target without losing the others.
  Use the same per-player count bound as spawn. The position argument in
  spawn and summon remains a location, even if an item goes to the issuer.
- Heal, kill, travel subjects, game mode and the native player-action
  group already iterate matches. The travel destination and the camera
  subject each determine one position. Slot writes mutate one owned
  instance. Inspecting a slot has no such restriction.
- Private messages address a single conversation. Kick, ban, unban,
  op and deop identify accounts, including members without a world body.
  Preserve explicit identities for access changes and ambiguous names.
- The Mod API already returns the complete selection. The sample does
  not narrow it. The bundled Craft commands do. Their argument grammar,
  operations, per-player outcomes and hints are tracked together in
  [Craft commands](../todo/craft-command-contract.md).

## Delivery findings

An empty backpack slot could still reject a hand-only tool. The first
two-client check caught the receiver destroying such items after the
host counted them as delivered. The host now considers native hand
slots, and the recipient drops the original instance if a live slot or
container can no longer accept it. Manual handovers keep their return
path.

The first of two consecutive owner reports could also undo the second
grant on the host before its transfer reached the recipient. Reports
now share a frame capture. Across frames the host retains unacknowledged
grants only while the item is still carried by the recipient and the
slot or parent remains available. Once acknowledged, later moves and
removals take effect normally.

## Run sheet

- [x] **6** — Audit every command and mod entry point for unjustified single-target restrictions. Exercise self, another player, multiple matches and no matches. Keep only restrictions required by the operation and explain them.

- [x] **33** — Give a chosen quantity to each target. Remove slot selection. Fill available inventory space automatically, then drop the remainder at the recipient. Verify partial capacity, rejection, replication and no duplication.

- [x] **45** — Localize item names in results for each reader, including a plasma cutter granted by namespaced ID. Check both built-in and mod items.

## Verification

The focused run passed 730 tests. The count, hand restriction and
partial-report cases each failed before their fixes. The receipt tests
cover permission, malformed counts, no matches, a refusal alongside a
successful delivery, state per copy, actual hand indices, bag changes
and the first report after receipt.

Run `command-give` on a fresh Direct IP pair with Casualties Craft.
The Release acceptance build was
`0.1.0+978a212515fbed8072512f251ab6c030bc72cfd1-dirty`.
Both installs matched 61 files and verified 388 patches. SHA-256
prefixes matched on both ends for the plugin (`16EB8E29E7B0`),
adapter (`DF6E9E74EB60`) and runtime (`0704321C6193`).

- Obsolete slot syntax, zero and an empty match created no items.
  The host granted four plasma cutters per player. Each side held
  two and saw four loose. The sender read the English item name.
- The fixture made the host predict one extra usable hand on the
  recipient for a second grant. Each side still held two. Both saw
  six loose and agreed on all ten identities after the guest rejoined.
- The guest then granted two chip jammers per player. Both ends saw
  four new identities and held two each. The sender saw the Chinese
  item name. Neither log recorded an inventory divergence on this run.
  This exercised two local languages and a forced stale prediction.
  It does not measure loss or latency on a public network.

The Release build and format verification passed. All 8,990 functional
tests and 1,010 normative checks passed after updating the wire baseline,
source references and the retired slot suggestion contract.
