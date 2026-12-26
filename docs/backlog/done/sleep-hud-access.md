# Sleep controls during play

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 1

## Design

[Sleep HUD](../../design/surfaces/sleep-hud.md) in `docs/design/surfaces/sleep-hud.md`.

## Expected outcome

When someone sleeps, an awake teammate may check who is resting several times. A sleeper may decide to wake later. Closing the current panel loses both paths until the roster changes. Keep the compact count and remove the separate close action. This keeps a single reversible way to show and hide details.

## How to repeat

Use the two-client `player-recovery-and-wake` case. Inspect the rendered host details
and guest compact control row. Use virtual input on the live controls and read the
sleeping state after waking. Confirm the HUD yields to foreground input and disappears
once both bodies are awake. Keep the ordinary voluntary, disabled and effect paths distinct.

## Run sheet

- [x] Expand, collapse and reopen with an unchanged roster on both sides. Preserve wake eligibility and reasons.
- [x] Yield to menus and text entry, return in compact form and disappear when sleep ends.

## Result on 2026-12-26

Passed on game `27388784` and CUO `0.1.0+b12854e0b9c09e3f8a2096f73fd022b6dc0ee96a-dirty`.
Both direct IP clients loaded the same development build and verified 369 patch targets.
The previous close action suppressed the only access to the roster and wake controls.
Removing it from both views leaves a reversible toggle for the entire sleep interval.

- Host. Expanded the roster, collapsed and reopened it, and saw the disabled wake explanation.
  Text input temporarily hid the panel. It returned compact, and the second sleeper changed
  the count to 2/2 and collapsed the open roster.
- Guest. Opened and collapsed details twice at 2/2 with virtual pointer input. The wake
  action remained beside Details and woke the local player. Both panels cleared when
  everyone woke. Sleeping pills and mushroom tails still prevented voluntary waking.
- Captures showed the host roster and the guest compact row without a close button at
  1280 by 770 in Chinese. Other resolutions and translations were outside this visual check.
  The paired case completed without warnings or errors on either side. An earlier read
  caught both old and new controls during layout. The probe now waits for active,
  positioned controls and the expected count.
- The solution built cleanly. All 685 focused UI, sleep and wake checks passed, including
  the foreground-input policy and a regression that failed with the old close action.
