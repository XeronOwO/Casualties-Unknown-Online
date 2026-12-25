# Private playtest package with a second client

- Status: Done
- Priority: High
- Category: Live acceptance / Private package

The [December 18 acceptance record](../../evidence/acceptance/private-playtest-20261218.md)
holds the package scope, case history, Steam pair observations, warning audit and
the remaining visual caveat. The two current Full ZIPs are private friend-test
packages. They include BepInEx and `steam_appid.txt`; separate English and
Simplified Chinese install notes are included in each archive. No public tag or
release was created.

## What landed

- Replacing a reconnecting player's registration retires only the confirmed old
  player row while preserving the current player's challenge item.
- Restored ground items defer physics to the native chunk and time-scale check,
  so unseen objects do not fall into adjacent liquid before first visibility.
- Temporary inventory slots are detached before destruction and cannot publish
  a copied bag as a persistent world item.
- The Steam pair completed cold friends-only join, reconnect and Steam/IP/Steam
  transport handoff. Stale lobbies were rejected; the replacement lobby joined.
- `/heal @a` replies used the players' displayed names. `/save`, tile damage and
  a single ordered menu-return save survived Continue in another lobby.
- Standard excludes Pinyin Search. Pinyin adds only that client-side extension.

## Verification

The full 108-case IP matrix is retained as historical evidence. On production
build `383006c5`, 106 cases passed; two fixture false negatives were corrected
and both cases passed on the later candidate. The full suite recorded 7,805 main
tests and 888 normative gates. Final package startup reached 351 patch targets
on each edition with no startup warnings or errors. The package builder checked
each archive against its expected entries and source hashes.

All 68 item-custody intervals in the full warning rollup resolved in the same
world. Inventory-empty captures, interrupted-save errors and stale-lobby
messages were classified against the corresponding case readings; no unresolved
world divergence remained. Physical preferences, plugin trees and 12,306 save
files matched their pre-test inventories after restore. The Guest A Steam client
was left running; only the owned game test processes exited.

## Limits

The Steam session was friends-only, not a general public-WAN test. The original
image's exact two-lantern identity discrepancy and trash-bag/food overlap were
not reproduced identity-by-identity; the paired transfer fixture instead had
matching counts and positions, including nine dog food and nine lanterns on
both clients. Keep that visual observation available for the user's friend
playtest, but it is not a confirmed release-blocking defect.
