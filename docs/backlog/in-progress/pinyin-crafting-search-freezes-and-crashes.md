# Pinyin crafting search stalls and can terminate the game

- Status: In progress
- Priority: Critical
- Category: Pinyin Search / native crafting UI
- Source: Owner feedback, 2026-12-27

## Player outcome

Typing into the crafting search field should update matching recipes without freezing the game or terminating the session. Pinyin matching must remain useful for Chinese names while ordinary native text searches continue to behave normally.

## Scope

- Trace the complete native crafting-search path with Pinyin Search enabled, including repeated key input, list refresh, matching, and cleanup after success or an exception.
- Identify and remove the cause of the multi-second main-thread stall and abnormal exit. Do not treat one slow helper or one test seam as the entire scope before following the live input path.
- Preserve native literal matching and the supported pinyin forms. With the feature disabled, the native search path must remain unchanged.
- Keep matching bounded and avoid work that grows unnecessarily with each input event or visible recipe.
- Add diagnostics for the pinyin-enabled refresh. Log each managed exception escaping that refresh with its type and stack while preserving the failure. Log every refresh taking at least 50 ms with elapsed duration and useful context, without raw query text or per-match success messages. Do not suppress relevant exception or slow-refresh events with rate limits, sampling, or time-window deduplication. If evidence points to a native crash that managed logging cannot observe, use an application-scoped local dump for that run rather than adding broad permanent crash hooks.
- Do not alter console completion or unrelated search surfaces unless the shared cause reaches them.

## Investigation checkpoint — 2026-12-27

- The current development log snapshot contains no Pinyin Search entries. That does not rule out a failure that terminates the process before managed logging can run.
- Source tracing found a recursive call path: the Harmony prefix for `string.Contains(string, StringComparison)` calls `NameSearchMatcher.Matches`, whose literal branch invoked that same overload while the refresh scope remained active. The shipped-assembly contract test observed that call before the repair. The literal branch now uses `IndexOf` so it does not re-enter the patched overload.
- Change necessity is `code-change`: logging alone cannot make a recursive refresh complete. The first repair boundary is the shared name matcher and its crafting-patch contract. The refresh finalizer will also report each escaping managed exception and preserve it for normal propagation.
- The matcher contract test failed before the repair because the built matcher called the patched overload. The exception-finalizer contract tests failed against the previous no-argument finalizer, then confirmed scope cleanup and propagation of the same exception. After the repairs, all 87 Pinyin Search tests pass. Every refresh taking at least 50 ms will be logged with elapsed time, query length and comparison count. A development-game check remains outstanding.

## Acceptance

1. Reproduce the issue through the ordinary crafting screen and identify the causal path from a typed character to the stall or exception.
2. Focused tests cover pinyin matching, literal matching, repeated refreshes, and cleanup after an exceptional refresh.
3. On a development game build, type and edit representative pinyin and ordinary queries in the crafting field, clear the field, and repeat after reopening the screen. The game remains responsive and does not exit.
4. Confirm that the same field retains native behavior with Pinyin Search disabled and that matching recipe rows remain correct in both modes.
5. Each managed exception escaping the crafting refresh is recorded with useful type and stack information without being swallowed. Each pinyin-enabled refresh taking at least 50 ms is recorded with elapsed time, query length and comparison count. Neither diagnostic class is rate-limited, sampled, or deduplicated by time window. Raw input text and per-matching-recipe success messages are omitted.
6. If the process still exits without a managed exception, collect a local application dump only if needed, keep the capture scoped to the game executable, and remove disposable artifacts after analysis while preserving any evidence required by the ticket.
7. Record the observed duration, build identity, and any remaining limits without treating a passing unit test as proof of the in-game path.

## Run sheet

- [ ] Reproduce the player's crafting-search path and trace the per-input refresh through pinyin matching and cleanup.
- [x] Implement the matcher repair and cover matching, repeated refresh and exceptional cleanup with focused tests.
- [ ] Verify typing and repeated searches in the development game build with pinyin enabled and disabled.
- [ ] Record the build, focused results, live observations and remaining limits, then complete the scope check before closing.
