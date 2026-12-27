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
- This is a source-traced gap. It has not yet been tested as a negative live two-client scenario.

## Design

Treat session-wide recipe knowledge as a distinct fact from a recipe's native Intelligence requirement. When any member's native Intelligence progress makes recipes newly visible, those recipe identities become known to the session and every member's open list refreshes. Keep `Recipe.INT` unchanged for this path so native warnings and result quality still use the local crafter's actual Intelligence. Do not change `hasMadeBefore` or duplicate per-player first-craft rewards as a side effect of sharing visibility.

The shared knowledge is monotonic for the active run. The host merges member discoveries, broadcasts new ones, and supplies the accumulated set on entry and repair so dropped messages, reconnects and late joins converge. The existing blueprint unlock path remains responsible for setting `INT` to zero and is not replaced by this visibility-only fact.

## Acceptance

1. In a two-client world, keep the observer's crafting list open with no search filter and an all-recipes category. Let the other member make a successful first craft that crosses the native Intelligence visibility boundary. The new recipe appears in the observer's list without closing it, and its row binds to the correct recipe.
2. Repeat with host and guest as the member whose Intelligence crosses the boundary. With a third member available, verify that every other connected member receives the recipe. Duplicate or reordered delivery does not create duplicate rows or restore an older state.
3. Confirm that a recipient below the native Intelligence threshold sees the shared recipe while `Recipe.INT`, the local warning and the native result calculation remain unchanged. Confirm that sharing visibility does not grant another member's first-craft happiness or experience.
4. Verify the recipe list while the panel is closed, then opened, and while a matching search or category is active. Existing filters remain in effect and clearing them reveals the shared recipe.
5. Save and continue, reconnect a member, and admit a late joiner after discovery. Each receives the session's accumulated visibility set and the open list refreshes when applicable. Dropped live reports converge through repair.
6. Re-run the existing blueprint-unlock live and recovery checks to confirm a blueprint still sets its native recipe requirement to zero and synchronizes through the existing path.
7. Cover threshold detection, monotone host merge, duplicate reports, backfill, invalid indexes and open-panel refresh in focused tests. Run the full solution tests and format checks because the shared protocol and save/entry contracts may change.
8. Record the tested build, per-client list state, local Intelligence and recipe requirement, the actual first-craft boundary, sync/repair observations and any limits in this ticket.

## Run sheet

- [ ] Trace every shipped path that can raise native Intelligence and determine the smallest reliable transition hook for newly visible recipes.
- [ ] Add a session-wide visibility fact without changing native recipe difficulty, local warnings or first-craft rewards.
- [ ] Extend persistence and network entry/repair coverage so a discovered recipe remains known to current, reconnecting and late-joining members.
- [ ] Add focused tests for transition detection, authority, peer fan-out, idempotence, recovery and UI refresh.
- [ ] Verify the live boundary in both host-to-guest and guest-to-host directions, then check all connected peers and the low-Intelligence recipient's native crafting outcome.
- [ ] Re-run blueprint-unlock checks, document the cross-surface review, and complete the backlog scope check before moving the ticket to done.
