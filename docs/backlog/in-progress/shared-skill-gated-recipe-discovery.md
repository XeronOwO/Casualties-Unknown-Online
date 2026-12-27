# Share recipes revealed by a member's Intelligence

- Status: In progress
- Priority: High
- Category: Multiplayer crafting / recipe visibility
- Source: Owner feedback, 2026-12-28
- Related: [recipe-unlock fallback and backfill](../done/recipe-unlock-fallback.md), [crafting search and row refresh](../done/pinyin-crafting-search-freezes-and-crashes.md), [crafting model](../../design/game/crafting.md), [crafting interaction](../../design/mechanics/crafting.md)

## Player outcome

When one member's Intelligence progress makes a previously hidden native recipe visible, the recipe appears for every member in the current session, including a member whose crafting panel is already open. Each member keeps their own Intelligence, native warning and crafting result quality. No player has to share the recipe manually or reopen the panel to receive the update.

Blueprint unlocks already use a separate synchronized path and continue to reach all members. This ticket covers skill-gated visibility that changes when a member's Intelligence rises.

## Source finding

- The native `Recipe.visible` getter returns `specialKnown || PlayerCamera.main.body.skills.INT - this.INT >= -3` (`reversing/Assembly-CSharp/Assembly-CSharp/Recipe.cs`). Skill-gated visibility is evaluated from the local player's body.
- `Recipe.TryMake` passes the unchanged recipe `INT` to `RecipeResult.SpawnResult` and awards Intelligence experience on the first successful craft. Setting a recipe's `INT` to zero would therefore change both visibility and the local craft outcome.
- `CraftingSync.OnItemUsed` sends a recipe unlock only when the used item has a `BlueprintScript`. The receive path writes `Recipes.recipes[index].INT = 0`, and the existing unlock snapshot/backfill covers that blueprint state. No current send path records the newly visible recipes caused by a member's Intelligence increase.
- `WorldGeneration.Awake` calls `Recipes.SetUpRecipes`, which replaces the static recipe list. Shared discoveries must be reapplied to a regenerated table and included in saved run facts, or they can disappear during layer changes or Continue.
- The native `specialKnown` flag is only read by `Recipe.visible` and is also used by CUO's mercenary-scarf visibility rule. It can expose a recipe without changing `Recipe.INT`; the shared sync path projects its own `SharedKnown` fact through this flag while preserving each crafter's native warning and result calculation. The two facts must stay separate so a mercenary-only visibility rule is not broadcast as an Intelligence discovery.
- The first live run exposed a second boundary in the existing blueprint path. A synchronized blueprint unlock reached the
  recipient while the table was intact, but a direct native `Recipes.SetUpRecipes()` rebuild recreated the row with its
  original `INT` and dropped the unlock. The adapter now keeps the run's known blueprint indexes, re-applies them by index
  whenever the native table instance changes, and refreshes an open panel. The set is cleared with the run epoch and is
  also seeded from saved `INT == 0` rows.

## Design

Treat session-wide recipe knowledge as a distinct fact from a recipe's native Intelligence requirement. When any member's native Intelligence progress makes recipes newly visible, those recipe identities become known to the session and every member's open list refreshes. The native `specialKnown` flag can make a recipe visible without lowering its `INT` value, so it is a candidate representation for this fact. Keep `Recipe.INT` unchanged for this path so native warnings and result quality still use the local crafter's actual Intelligence. Do not change `hasMadeBefore` or duplicate per-player first-craft rewards as a side effect of sharing visibility.

The shared knowledge is monotonic for one run epoch. The host merges member discoveries, broadcasts new ones, and supplies the accumulated set on entry and repair so dropped messages, reconnects and late joins converge. The recipe snapshot carries the run epoch so delayed data from an earlier run is refused. Reapply shared visibility when the game's recipe table is rebuilt, and save a separate `SharedKnown` marker with the native recipe rows so a Continue in a fresh process restores the run knowledge without exporting unrelated `specialKnown` facts. The existing blueprint unlock path remains responsible for setting `INT` to zero and is not replaced by this visibility-only fact.

## Acceptance

1. In a two-client world, keep the observer's crafting list open with no search filter and an all-recipes category. Let the other member make a successful first craft that crosses the native Intelligence visibility boundary. The new recipe appears in the observer's list without closing it, and its row binds to the correct recipe.
2. Repeat with host and guest as the member whose Intelligence crosses the boundary. With a third member available, verify that every other connected member receives the recipe. Duplicate or reordered delivery does not create duplicate rows or restore an older state.
3. Confirm that a recipient below the native Intelligence threshold sees the shared recipe while `Recipe.INT`, the local warning and the native result calculation remain unchanged. Confirm that sharing visibility does not grant another member's first-craft happiness or experience.
4. Verify the recipe list while the panel is closed, then opened, and while a matching search or category is active. Existing filters remain in effect and clearing them reveals the shared recipe.
5. Cross a layer boundary, save and continue, reconnect a member, and admit a late joiner after discovery. Each receives the session's accumulated visibility set and the open list refreshes when applicable. Dropped live reports converge through repair.
6. Re-run the existing blueprint-unlock live and recovery checks to confirm a blueprint still sets its native recipe requirement to zero and synchronizes through the existing path.
7. Cover threshold detection, monotone host merge, duplicate reports, backfill, invalid indexes and open-panel refresh in focused tests. Run the full solution tests and format checks because the shared protocol and save/entry contracts may change.
8. Record the tested build, per-client list state, local Intelligence and recipe requirement, the actual first-craft boundary, sync/repair observations and any limits in this ticket.

## Live verification

The committed runtime build `0.1.0+8da5305d663f3b8616fdf63fee97e5d9e6b6b32d` was deployed to the owned Acceptance
installation. Probe-only commits `e7a04051079bdf2eda8a6ce0ad2da427c4c333a4`, `88e1855f5d91e4f36a42523ca7dea11fe108890c` and
`fc0782e5812248e32ef0538acfcbba1537758507` are test tooling only and do not change the runtime artifact. The raw run records
remain in the task-owned Acceptance workspace and are not repository evidence references.

- Guest-to-host Intelligence discovery passed on the repaired build. The guest's first real syringe craft moved local
  Intelligence from 8 to 9 and made recipe index 1 visible. The host stayed at Intelligence 7 with recipe requirement 12,
  `nativeVisible=false`, `specialKnown=true`, `rowBound=true`, `matchingRows=1` and `panelOpen=true`.
- Host-to-guest discovery passed through the live detector path. The host crossed recipe index 27 from Intelligence 11 to 12
  for a recipe with requirement 15. The guest stayed at Intelligence 10 and observed `nativeVisible=false`,
  `specialKnown=true`, one bound row and an open panel.
- A guest used a real blueprint for recipe index 13. The guest's native use changed that row from `INT=18` to `INT=0`, and
  the host's already-open panel observed `recipeIntelligence=0`, `rowBound=true`, `matchingRows=1` and `panelOpen=true`.
- The native recipe table was rebuilt on both clients. After each rebuild, the shared Intelligence row and the blueprint row
  remained present in the open panel. The host again observed index 1 at `INT=12` with `specialKnown=true`, and index 13 at
  `INT=0`. The guest observed index 13 at `INT=0` and index 27 remained `specialKnown=true` after its rebuild.
- A three-member late-join check on the preceding committed runtime proved that a third member entering after the guest's
  Intelligence discovery received the shared row through the entry snapshot. The repaired build's new table-rebuild behavior
  was separately rechecked on both current clients. The native result-quality and first-craft reward remain local by focused
  tests and were not inferred from the visibility observation.

The initial run on the pre-fix implementation also supplied the decisive negative evidence: after a native recipe-table
rebuild, the shared Intelligence row survived but the blueprint row reverted from `INT=0` to `INT=18`. That failure is fixed
by `fix(crafting): restore blueprint unlocks after recipe table rebuild`.

## Run sheet

- [x] Trace the native Intelligence visibility threshold and add an adapter scan triggered by local Intelligence or recipe-table changes, covering every shipped XP source through the resulting skill value.
- [x] Add a run-scoped visibility fact without changing native recipe difficulty, local warnings or first-craft rewards.
- [x] Extend saved recipe rows and network snapshots so discovered recipes survive table rebuilds, Continue, entry, repair, reconnect and late join.
- [x] Add focused tests for the native threshold, host/guest reports, peer fan-out, idempotence, loss recovery, stale-run rejection, wire fields and saved recipe state.
- [x] Verify the live boundary in both host-to-guest and guest-to-host directions, including a low-Intelligence recipient with an open panel. The three-member late-join path is covered by the preceding committed runtime run.
- [x] Re-run blueprint-unlock checks, validate the live table rebuild and open-panel refresh, document the cross-surface review, and add the table-rebuild regression test. The remaining release gates are the full solution test, format check, evidence closeout and backlog scope check.
