# Pinyin crafting search stalls and can terminate the game

- Status: In progress
- Priority: Critical
- Category: Pinyin Search / native crafting UI
- Source: Owner feedback, 2026-12-27

## Player outcome

Editing the native crafting search field should keep the game responsive and retain the game's normal recipe ordering, filtering, row contents, tooltips, click behavior and availability presentation. The native row lifecycle should avoid needless repeated object creation where safe. Pinyin matching remains optional and useful for Chinese names, while ordinary native searches work in every language.

## Scope

- Trace the complete native crafting-search path with Pinyin Search enabled, including repeated field edits, list refresh, matching and cleanup after success or an exception.
- Verify refreshes that change the native result set after crafting raises Intelligence and after a remote blueprint unlock, including while the crafting panel is already open. Reuse the existing [recipe-unlock mechanism and evidence](../done/recipe-unlock-fallback.md) and sync-coverage matrix row I6; do not create a second unlock mechanism.
- Identify and address both matcher work and native recipe-row rebuild work. The Pinyin plug-in must not be required for the general row-reuse optimization, and the row optimization must remain active when Pinyin Search is disabled or absent.
- Preserve native literal matching, category selection, recipe ordering, row binding and supported Pinyin forms. With Pinyin Search disabled, only the added matcher is inactive; the shared native UI optimization remains available.
- Keep matching bounded and avoid work that grows unnecessarily with each input event or visible recipe.
- Add diagnostics for the Pinyin-enabled refresh. Log each managed exception escaping that refresh with its type and stack while preserving the failure. Log every refresh taking at least 50 ms with elapsed duration and useful context, without raw query text or per-match success messages. Do not suppress relevant exception or slow-refresh events with rate limits, sampling or time-window deduplication. If evidence points to a native crash that managed logging cannot observe, use an application-scoped local dump for that run rather than adding broad permanent crash hooks.
- Do not alter console completion or unrelated search surfaces unless the shared cause reaches them.

## Design

Read [the native crafting model](../../design/game/crafting.md) and [the crafting interaction mechanics](../../design/mechanics/crafting.md). The player continues to use the existing field, recipe rows and click action. CUO's list-row reuse sits behind the native refresh so skill visibility, category and search filtering, ordering, row data and selection retain the game's path. Pinyin remains an independent optional matcher. First-time crafting can raise Intelligence and native `TryCraft` refreshes the list after the craft. A received blueprint unlock continues through the existing synchronized unlock path, which refreshes an open crafting panel.

## Investigation checkpoint — 2026-12-27

- Before the repaired build was deployed, the development log had no Pinyin Search entries. That did not rule out a failure that terminates the process before managed logging can run.
- Source tracing found a recursive call path: the Harmony prefix for `string.Contains(string, StringComparison)` calls `NameSearchMatcher.Matches`, whose literal branch invoked that same overload while the refresh scope remained active. The shipped-assembly contract test observed that call before the repair. The literal branch now uses `IndexOf` so it does not re-enter the patched overload. Commit `237ea8075` contains this matcher repair and the per-event managed diagnostics.
- The Pinyin matcher contract test failed before the repair because the built matcher called the patched overload. The exception-finalizer contract tests failed against the previous no-argument finalizer, then confirmed scope cleanup and propagation of the same exception. Logger tests verify that repeated slow-refresh finalizer calls each emit a warning, an escaping managed exception emits an error with its stack, the same exception is returned, the scope is cleared, and no query text appears in messages.
- Inspection of the installed native `PlayerCamera.RefreshRecipeList` shows that it checks recipe availability before text filtering, destroys every current result-row object, creates a new list, then instantiates a `Special/RecipeBox` object for each visible result. The native UI does not reuse those row objects. That is a general native UI cost and is independent of Pinyin matching.
- The chosen architecture keeps recipe-row reuse in the Game Adapter so all users receive it, including English-language users without the Pinyin plug-in. Pinyin matching stays a separate optional feature and can default off in English. This is a design decision based on the shared native refresh path, not a requirement to enable Pinyin Search.
- The first 20-edit timing comparison was discarded as a one-event baseline. Its fixture timed the requested field change, then restored the prior field in `finally`, which synchronously triggered a second refresh outside the measured interval. A corrected fixture now leaves the requested field/configuration state in place and resets it in a separate invocation.
- Before native row reuse, ten corrected one-event samples showed the native clear-and-rebuild of 89 rows at 12.7–22.5 ms with Pinyin enabled (median 17.8 ms), and 13.5–22.3 ms with it disabled (median 17.1 ms). The nonmatching query refreshes were 6.9–11.2 ms enabled (median 7.9 ms), and 6.6–8.3 ms disabled (median 7.0 ms). No rows were reused in this baseline. These small samples are a comparison baseline, not proof of a universal hitch or frame-time guarantee.
- The current installed catalog contains Chinese recipe names. The native field listener returned one row for a three-letter Pinyin-initial query among 89 visible rows when Pinyin Search was enabled. The earlier ticket claim that the catalog lacked Chinese recipe names was incorrect and is withdrawn.
- Before the Pinyin no-dictionary fast path, a focused allocation check measured 98,304 bytes across 128 warmed ASCII-only misses (768 bytes per miss). The matcher now checks for dictionary readings before entering its recursive state-set algorithm. The same focused check passes with zero managed allocations on that ASCII-only miss path. This matcher-only result is separate from total native refresh timing.
- The current uncommitted implementation pools native recipe rows under the content transform, preserves native filtering and binding, clears each reused button's prior runtime listeners, reuses its tooltip component and leaves ordinary row field updates to the game. Harmony shape checks disable pooling if any required native site changes. Focused row-patching contract tests currently pass 7/7. Live verification of reuse, click binding, tooltip updates, row counts and post-change timings remains pending.
- Build `0.1.0+237ea8075d1f7e2cabbc11c06fa27d4ceaf6e250` was deployed to the isolated development profile before the row-pooling change. Earlier corrected measurements exercised the actual native change listener by setting the field once per in-process acceptance call. The Pinyin config was restored to enabled at the end of that run. Physical key, caret and backspace events were not separately simulated.

## Acceptance

1. Trace the ordinary crafting field's change listener into the refresh path and pin the recursive matcher call in the shipped assembly. The old defect is not deliberately reintroduced into a live game.
2. Focused tests cover positive Chinese Pinyin matches, literal matches, repeated refreshes, logger behavior and cleanup after an exceptional refresh. Contract tests verify the native row factory and tooltip are reused only when the expected native patch shape is present.
3. On a development game build, exercise separate edits through the native crafting field listener, clear the field, and repeat after reopening the screen. The game remains responsive and does not exit. State explicitly when physical key, caret or deletion events were not simulated.
4. Confirm that the same field retains native behavior with Pinyin Search disabled and compare actual recipe-row counts for matching and nonmatching queries available in the installed catalog. Verify reuse counts across repeated native refreshes and confirm that the game still selects the intended recipe when a reused row is clicked.
5. Verify native row text, intelligence value, icon, availability color, tooltip and category/search behavior after row reuse. Perform a first craft with Intelligence experience just below the next level and confirm the native craft raises Intelligence and reveals a previously hidden recipe in the still-open list. In a two-client session, use a blueprint on the host while the guest keeps the crafting panel open and confirm the guest automatically sees the previously hidden recipe. The completed [recipe-unlock ticket](../done/recipe-unlock-fallback.md) remains the source for repair/backfill convergence; this ticket checks live peer delivery and its interaction with reused native rows.
6. Each managed exception escaping the crafting refresh is recorded with useful type and stack information without being swallowed. Each Pinyin-enabled refresh taking at least 50 ms is recorded with elapsed time, query length and comparison count. Neither diagnostic class is rate-limited, sampled or deduplicated by time window. Raw input text and per-matching-recipe success messages are omitted.
7. If the process still exits without a managed exception, collect a local application dump only if needed, keep the capture scoped to the game executable, and remove disposable artifacts after analysis while preserving any evidence required by the ticket.
8. Record observed durations, reuse counts, build identity and remaining limits. Compare enabled and disabled search with the same query and catalog conditions, and distinguish total refresh cost from the matcher-only allocation check.

## Run sheet

- [ ] Run focused Pinyin Search and row-patching tests after the native pooling implementation.
- [ ] Build and deploy the new Game Adapter to the isolated development profile.
- [ ] Exercise exactly one native field-change event per acceptance invocation. Reopen the panel, compare enabled and disabled search, verify positive Chinese Pinyin matching, row reuse, click behavior, row visuals/tooltips and slow/exception diagnostics.
- [ ] Stage the native syringe recipe materials, perform one first craft at the Intelligence level boundary, and verify the newly visible recipe and reused row in the open panel.
- [ ] In one host/guest acceptance world, keep the guest's panel open, use a real host blueprint for a recipe the guest cannot yet see, and verify the new guest row arrives automatically. Reuse the existing recipe-unlock convergence and late-join evidence for repair/backfill behavior.
- [ ] Record post-change one-event timings and reused-row counts against the corrected pre-pool baseline.
- [ ] Complete the cross-surface scope check and move the ticket only after the full requested outcome and residuals are accounted for.
