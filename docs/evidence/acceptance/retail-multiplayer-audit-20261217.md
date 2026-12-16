# Acceptance record — Retail multiplayer audit

- Ticket: `retail-multiplayer-audit` — verdict: moved to `done/`.
- Batch: `retail-audit-20261217` — ticket `retail-multiplayer-audit`.
- Runtime commit for the IP matrix and release package: `cad04965726fb1d42dc425b6bc02980f6f94da80`.
- Acceptance-test instrumentation commit: `18d58d9ce66f2cc8f51a4345965dd92dd5525454`; no runtime sources changed after `cad049657`.
- Deployed artifacts: IP matrix `0.1.0+cad04965726fb1d42dc425b6bc02980f6f94da80`; clean Debug deployment and Steam repeat `0.1.0+18d58d9ce66f2cc8f51a4345965dd92dd5525454`.
- Run: IP matrix `2026-12-16T17:06:57Z`–`2026-12-16T18:19:15Z`; Steam repeat `2026-12-16T18:50:02Z`–`2026-12-16T18:55:34Z`. Host: physical install; boxed clients: Steam1, Steam2 and Steam3 as selected by each group.
- Dependencies: `game`, `steam`, `deploy`, `sandboxie`, `sandbox-alt`, `hotrepl`, `dotnet`, `input`.
- Artifacts: `retail-audit-20261217-pair-bk`, `bq`, `bl`, `bm`, `bp`, `bn`, `bt`, `three`, `crash`; `steam-check-20261217-dec17b`.

| # | Row | Class | Verdict | Evidence |
|---|---|---|---|---|
| 1 | Current IP acceptance census; every registered case is covered once by a passing result. | live + machine | pass | Matrix checker completed `106/106 unique passes`; the 109 attempts include three explicitly replaced failures below. Per-case windows and warning/error counts remain in the named local reports. |
| 2 | Layer 9 challenge start, arrival, restore and player/item registration. | live | pass | `pair-bk/a`, `retail-layer-9`: host and member registered distinct held item identities and recognized both players; both clients retained matching ground censuses through arrival and Continue. |
| 3 | Native openables, generated mount restore and interrupted item ownership. | live | pass | `pair-bl/a`, `lockpick` and `mounted-building`; `pair-bk/b`, `drop-mid-transfer`. Both opener directions, the same-cell sibling, generated mount/contents after Continue, and the rejoined member's transferred item were read from both views. |
| 4 | Three-player Continue and private chat. | live | pass | `pair-three`: both cases passed in 149.0 s suite wall; all three clients completed the shared-run and private-line checks. |
| 5 | Host crash and recovery with a connected member. | live | pass | `pair-crash`, `host-crash-restart`: host process restarted and restored the session; the case passed in 49.0 s. |
| 6 | Steam cold join, reconnect, Steam→IP→Steam, expired lobby and native invitation callback. | live | pass | `steam-check-20261217-dec17b`: marked host/member items and positions survived each transition; expired lobby was rejected, receive/peer counters stayed `0/0`, there were no illegal-direction discard warnings, the Steam shortcut was `true`, and exactly one invite callback was observed. |
| 7 | Release ZIP and installed acceptance build identity. | machine | pass | Game build `27388784`, `Assembly-CSharp.dll` SHA-256 `5F6C7BB747CD1F7D65756CAF41ECA3AC9162F8CF956DDF8DCB59A09464911773`. Release ZIP SHA-256 `A9C1D8CD6E3BA7BDF521928F65EE98D4F347B9CF24AF4DD7DD5A74140B992A8D` has 40 entries; all 39 payload files match Release outputs for `cad049657`. The later Debug acceptance deploy is separately verified by `tools/verify-deploy.ps1`: 34 CUO DLLs plus 1 + 2 + 2 bundled-mod DLLs match the `18d58d9ce` tree; ProductVersion is `0.1.0+18d58d9ce66f2cc8f51a4345965dd92dd5525454`. |
| 8 | Solution build, automated tests and format gates. | machine | pass | Clean `dotnet build` completed with 0 warnings/errors; normative gates passed 887/887, behavior tests 7,759/7,759, and `dotnet format --verify-no-changes` passed. |

## IP group readings

Warning/error counts are host/member within case windows; `Outside` is host/member outside-case logs. The save-interruption row deliberately injects two host errors and passed its recovery assertion.

| Run | Cases | Group wall / report total / setup (s) | Host W/E | Member W/E | Outside H/M W/E |
|---|---:|---:|---:|---:|---:|
| `bkA` | 8 | 518.2 / 497.2 / 3.8 | 547/0 | 532/0 | 1/0, 1/0 |
| `bkB` | 14 | shared / 498.3 / 43.4 | 29/2 | 12/0 | 1/0, 3/0 |
| `bq` | 1 | solo / 41.2 / 32.8 | 0/0 | 0/0 | 1/0, 2/0 |
| `blA` | 12 | 289.7 / 278.2 / 37.5 | 18/0 | 8/0 | 3/0, 2/0 |
| `blB` | 12 | shared / 267.4 / 39.6 | 11/0 | 6/0 | 1/0, 3/0 |
| `bmA` | 21 | 524.2 / 454.6 / 39.7 | 525/0 | 775/0 | 1/0, 3/0 |
| `bmB` | 12 | shared / 511.2 / 4.5 | 49/0 | 21/0 | 2/0, 0/0 |
| `bp` | 1 | solo / 86.8 / 32.9 | 7/0 | 2/0 | 1/0, 1/0 |
| `bnA` | 17 | 663.7 / 569.7 / 37.9 | 794/0 | 786/0 | 2/0, 5/0 |
| `bnB` | 7 | shared / 651.6 / 40.0 | 555/0 | 550/0 | 8/0, 13/0 |
| `bt` | 1 | solo / 102.0 / 34.4 | 0/0 | 4/0 | 1/0, 2/0 |
| `three` | 2 | solo / 149.0 / 36.7 | 4/0 | 3/0 | 3/0, 2/0 |
| `crash` | 1 | solo / 103.4 / 32.2 | 3/0 | 1/0 | 1/0, 2/0 |

## Failures and retests

- `pair-bk/b`, `cactus-contact` timed out without a collision (`footHits=0`, health 100, no hit sprite); isolated `pair-bq` passed with native contact and replicated damage. No production defect was reproduced.
- `pair-bm/b`, `host-after-continue` once read no host marker after the member joined. Isolated `pair-bp` passed with the item and instance intact at each checkpoint; the same case also passed in the correctly prepared `pair-bs/b` sequence. The unrelated `remote-trade` row in `pair-bs` had no trader precondition and is excluded from the matrix. No production root cause was established for the single marker timeout.
- `pair-bn/a`, `remote-backpack-nested` had the native cheat console open. The retail `PlayerCamera.HandleInput` returns while `ConsoleScript.active`; the corrected case closes it with the native console binding and requires the key-down answer count to advance. `pair-bt` passed on both clients. This was an acceptance-fixture defect, not a CUO input patch.
- `remote-liquid` passed its native low-INT hiding rule, showed liquid details after crossing INT 2, then restored the original value. No production defect was found.

## Residuals for the user

None for this audit. The independent `retail-difficulty-options` item still requires the owner's preset/rule choice and remains in `todo/`.

## Limits

The layer 9 member's world view was occluded by the Online UI modal in the retained frame, so this record relies on live field, item identity and matching ground-census readings, not a screenshot claim. The lockpick case drives `Openable.OnUse` and the native hand; pointer targeting is not claimed. Steam counters cover the measured expired-lobby window only; this record makes no total Steam packet-volume claim. The one `host-after-continue` timeout remains an unexplained intermittent observation despite two passing retests.
