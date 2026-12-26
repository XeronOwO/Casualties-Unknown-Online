# First actions of new enemies

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/mechanics/enemy-combat.md`](../../design/mechanics/enemy-combat.md)

## Observations on `97b841330`

The host announced four chases and seven bites from eleven newly spawned cave ticks. The guest discarded all eleven first actions before binding the corresponding enemies 0–57 ms later on its own clock. Whether any bite would have hit is unknown.

## Player outcome

The host and each member see the new animal begin its chase. The
member hears a nearby chase and can avoid its bite or a crystal's
lunge. Each body takes damage only on contact in its own view.
An attack from a vanished animal must never follow a player across
a layer change.

Hold early notices on the guest for at most 250 ms. An initial
two-client check delivered the new body in 44 ms but bound its row
at 296 ms. The adaptive stream can slow to one update a second.
Bring the next delta forward only for peers missing a first attacker's
state. Check for a late native copy or kernel fact while waiting. Check the binding
after applying its pose. Keep arrival order for each enemy without
making other enemies wait. Bound waiting work to 128 notices and
discard the oldest on overflow. Expired and cancelled identities
stay consumed. Removal before the first state must cancel a notice.

## Run sheet

- [x] Cover every affected attack family. Preserve ownership of hit tests and order around creation without replaying stale, duplicate or previous-layer attacks.
- [x] Exercise creation and attacks in both delivery orders. Check resulting actions on both peers, death before binding, timeout and reset.

## Verification on 2026-12-26 UTC

The guest used to consume the sequence and discard the action on a
missing binding. It now claims once and dispatches after the first
pose. When the copy or the kernel identity arrives last, a guest
with a pending action retries adoption. A confirmed removal also
cancels work for an ID with no stream row yet.

The solution built cleanly. All 456 focused tests and 186 selected
gates passed, as did format verification on the changed files.
`EnemyAttackLedgerTests` covers both orders for all three actions,
multiple enemies, duplicates, overflow, expiry, clock wrap and reset.
`EnemySyncServiceTests` covers removal before state and advancing
only recipients missing the first pose.

Run `enemy-opening` on a fresh owned direct pair. Both processes
verified 375 patches on `0.1.0+4433f2b70cb186fe3c903dad268b66348c0003b2-dirty`.
Installed SHA-256 prefixes were `794EC5AF8E9A` for the plugin,
`AE6B37C1619B` for the adapter and `DA9B9561023E` for the runtime.

- The host announced chase and bite twice from the same native tick,
  then two lunges from a single crystal. The guest held the first
  pair until binding 47 ms later and the first lunge for 28 ms.
  Each chase ran once. Both bites and both lunges missed the distant
  guest exactly once. No warnings or errors during the case.
- In an earlier stress setup, announcements preceded host creation
  and guest log queries ran in the game. A binding at 518 ms expired
  as designed. The repeatable check creates the native actor before
  announcing and reads logs externally. It checks local misses and
  ordering. It cannot establish whether any original bite connected.
