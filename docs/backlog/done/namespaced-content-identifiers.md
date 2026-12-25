# Use the full namespace for content identifiers

- Status: Done
- Priority: Medium
- Source: User request, 2026-12-22.

## Desired behavior

The canonical namespace for CUO-owned content identifiers is
`casualties_unknown`. Replace the short `cu` namespace wherever it identifies
game or mod content. Include items, blocks and every other namespaced content
kind found during the audit. Preserve each identifier's local name unless a
separate reason to rename it is recorded.

The project has not been released. This work does not require compatibility
aliases, old-save migration or old-protocol support.

## Scope and acceptance

1. Inventory namespaced content identifiers in source, registration and
   catalogue data, assets, generated resources, commands, saved content
   references and the public Mod API. Distinguish content IDs from unrelated
   uses of the text `cu`.
2. Change every CUO-owned content namespace from `cu` to
   `casualties_unknown`, including item and block IDs and any additional
   content namespaces discovered by the inventory. Keep the local identifier
   stable unless separately justified.
3. Update all definitions, lookups, references, examples, developer
   documentation and tests that use the changed content IDs. Ensure no
   canonical CUO content ID remains under `cu`.
4. Verify registry resolution and affected content behavior, run the relevant
   test suites and repository checks, and record the inventory and results.

## Design

Read [console mechanics](../../design/mechanics/console.md)
(`docs/design/mechanics/console.md`) and the [command overlay resource-ID
rules](../../design/surfaces/command-overlay.md)
(`docs/design/surfaces/command-overlay.md`) for the current namespaced
resource-location contract and its display and completion behavior.

## Inventory and player flow

The native item table, the world palette and the player selector supply
the built-in addresses. Mod discovery reserves `ContentId.BuiltInNamespace`.
Other registered kinds use the declaring mod's namespace. Crafting labels
and SNBT strings are data supplied by their authors. Prefab names, native
item keys, block indices, saved references and wire values keep their own
formats. No asset or generated catalog defines another built-in prefix.

A player typing a command still needs to see the world and the selected
block. Keep the existing overlay and seven-row list. A bare path can narrow
the list. Show the full address beside the localized description when it
fits and preserve the distinguishing path on long rows. The active detail
can show the entire address. Widening the panel would obscure the target.
Tab inserts the full address. State completion shows just the next key,
keeps the address in the draft and scrolls with the caret. Escape dismisses
the overlay without applying an edit. Reopening starts a fresh query.
A malformed address must give an example in the reader's language so the
player can correct the command without changing the world.

The existing overlay, input renderer, selector menu and prior
[command checks](../done/direct-commands.md) establish the flow. In four
constrained-width tests, `LabelWithin` returned the entire resource ID
and the overlay clipped its right end. First shorten the namespace with an
ellipsis. Only if the path itself cannot fit, show both ends of the path.
Keep the active detail and the insertion unchanged. This only affects the
label. A mod may register `cu` as its own namespace. An unregistered
`cu` has no fallback to built-in content.

## Verification

Four of five initial checks reproduced the old contract. All 292 focused
checks passed after the change. Coverage included ownership, discovery,
injection, lookup, spawning, held state, tiles, selectors and pinyin search.
Both `/give` and `/summon item` rejected a malformed ID with the canonical
example in English and Chinese before calling the creation path. All 28
checks in that group passed. The four narrow-row regressions passed in a
99-check group, including both ends of a 91-character path.

The Debug solution build passed with zero warnings and errors. All 8,193
functional tests and 923 normative gates passed. The format check requested
zero changes across 3,982 files. The API snapshot and five affected pairs
of English and Chinese pages reflect the same namespace.

### Two-client acceptance, 2026-12-25

The first sandbox launch stopped before any case started. After service
recovery the direct IP pair ran from 01:51:46 to 01:53:37 UTC on game
`27388784`. Both clients loaded
`0.1.0+96e3d91a2c9eb4b6fb336e3cd46207de8f378fcd-dirty`.
Both matched all 54 deployment files and verified 367 adapter targets.
The tested Git source tree under `src` was
`136598f2670952ee13ca52fa9b029267ec67e700`.

| Assembly | SHA-256 |
|---|---|
| Abstractions | `2C020E6496E65D49E10F97485EEC867E472758014ACFD67BD024D99D03F21FC1` |
| Plugin | `AEAAF7F8275C8D90E3D98DD29756936D39DC1E6ECCA414F3D96D0F95F806EC7D` |
| Runtime | `66AE29D8AFBDD6C58151A8BFD23579B89D4443C8A82B2CA8F4A2429889DA2D6F` |
| GameAdapter | `1ABADC8D15BD17ED4ADC12452C78369FC07AB1B8652F56794CAD2CAEACF235B9` |

The suite took 111.0 s including 30.0 s of shared setup. Setup below
includes connection time. Counts are warnings/errors. The 131 other cases
retain their [milestone results](../../evidence/acceptance/private-playtest-20261220.md#milestone-checks).

| Case | Result | Setup (s) | Case (s) | Total (s) | Host | Guest |
|---|---|---:|---:|---:|---:|---:|
| world-commands | PASS | 19.9 | 46.3 | 66.1 | 6/0 | 3/0 |
| console-completion | PASS | 0.8 | 12.6 | 13.3 | 0/0 | 0/0 |

The host reported `edit.tile` for `cu:glass` and all six foreground cells
stayed empty. The unprivileged guest could not edit them either. With
permission the guest completed `casualties_unknown:glass` in `/fillbg`.
Both clients read six background cells of 7. The host filled the foreground
with wood. After air edits, cloning, reconnect and Continue, both clients
still read six foreground cells of 11 and six background cells of 7.

At 1280 × 770 the host saw seven of 302 entries, scrolled to the last entry
and accepted the full wrench ID. Typing `waterbottl` showed
`casualties_unknown:waterbottle` beside its description. Tab inserted the
full ID, then completed `Liquids:` and `Favourited:` without losing the
earlier state. The 107-character draft scrolled to its end. The input
remained focused with the IME anchor at x = 660 inside the 38–694 field.
Both players saw `casualties_unknown:player` with a Chinese explanation.
The guest's glass candidate and completed command fit beside the play area.

Outside the cases the suite counted 1/0 on the host and 2/0 on the guest.
The logs include sample mod warnings and the planned disconnect. Item
custody settled at 367 rows and 367 objects with zero mismatches on both
clients. The isolated guest could not initialize Steam at startup. This
run used in-process input and background capture. Steam lobbies, physical
keyboard input and desktop focus were outside the check.

Both managed clients exited. All 25 pre-existing configuration files
retained their hashes. The local evidence includes both logs, the report,
the restored world and 64 verified frames. Cleanup sent 312 intermediate
frames, isolated test configuration, an empty index and a duplicate save
to the Recycle Bin (82.496 MiB).
