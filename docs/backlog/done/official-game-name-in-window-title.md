# The window title must use the game's official Chinese name

- Status: Done
- Acceptance (20261001-j): Both checks passed. The Chinese title uses the official name and the English title is unchanged. See `docs/evidence/acceptance/official-game-name-in-window-title-20261001.md`.
- Priority: Medium
- Category: Localization / Online UI
- Correction (2026-09-27): Use the game's official Chinese title in its published word order.
- Related: `done/online-ui-layout-and-input-detail-pass.md` (the window the string is read on),
  `docs/standard/terminology.txt`

## Problem

The Chinese title in the Online window transposed the two halves of the game's official name.
Restore their published order and keep the localized Online suffix.

## Acceptance criteria

| # | Scenario | Expected |
|---|---|---|
| 1 | A Chinese client opens the Online UI window | The official Chinese game title appears first, followed by the localized Online suffix |
| 2 | An English client opens the Online UI window | The title is unchanged (`CASUALTIES UNKNOWN: ONLINE`) |

## What landed

- `LocalizationCatalog.Chinese["window.title"]` carries the corrected title.
- `LocalizationServiceTests.TheWindowTitleUsesTheGamesOfficialChineseName` pins the official name with the
  correction and its date, so the reversed form cannot come back.

## Limits

- The mod's own window title is the string in scope; the game's own menus are the game's text, not CUO's.
- The frame was captured from the deployed build of the 2026-09-27 run (`ui2-fixed-*` in the directory
  `AGENTS.local.md` names); the next acceptance batch re-deploys the committed artifact and judges the rows.
