# Player colour selection

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 4

## Design

[Online window](../../design/surfaces/online-window.md) in `docs/design/surfaces/online-window.md`.

## Expected outcome

Replace the ambiguous automatic choice with a random colour action. Place it with the swatches if space permits. Show the actual current colour and preserve the selection.

## Player journey

Someone joining a group can pick a familiar swatch or try another colour
with a single click on Random. The current swatch always shows the result.
For a closer match, open that swatch to see a larger colour field above
and to the left. Dragging changes the preview as the pointer moves. Read
the three channel values and adjust a channel by one without having to
aim for a particular pixel. Other players should see the chosen colour
and the choice should survive closing the window and returning.

The picker should fit at compact sizes, keep a drag until release even if
the pointer leaves the field and dismiss on a separate outside click.
Neither gesture should operate a setting or the game behind it. Switching
pages, closing the window or losing focus must leave no stray input.
Check the normal and compact views in both languages, including a guest
changing colour in a running session.

## Interaction choices

Use a saturation and brightness field with a separate hue strip. Keep
the chosen hue while crossing grey or black. Include RGB values with
single-step controls, retain alpha from hex and show changes immediately
on this computer. On release save and announce the result once. Escape
or loss of focus cancels an unfinished drag. Random chooses a visible,
distinct opaque colour without consuming any of the game's random state.
Keep the existing per-player default for an unset preference.

## Run sheet

- [x] Check repeated randomization, presets and the resulting local and remote display.
- [x] Optional enhancement: let the current swatch open an anchored picker above and to its left. Support continuous primary-button dragging with no click-through, safe release outside and fitting near edges. Prefer a simple spectrum with brightness and 0–255 RGB values for inspection or fine adjustment.

## Delivery and evidence

The random action sits with all eight presets. The current swatch opens
the picker, and incomplete hex edits leave the saved colour intact.
The initial three failures in the updated UI checks exposed the old
reset action and the passive current swatch. The first live check also
found that a hard-coded red differed by one channel unit from the game's
own preset. Compare against the live palette and send the same byte
values the local settings store so that a later join uses the same colour.

Reproduce with `player-color-picker` on a fresh two-player Acceptance
session. Build `0.1.0+8079df7249acc18876bec03786a80aff3212018b-dirty`
had SHA-256 prefixes GameAdapter `6753583337A8`, Runtime `557D8BBFD9BC`
and Plugin `65DE3507F6DD`. Both clients verified 375 patch targets.

- The guest used the virtual pointer at 1280 by 770 in English and
  960 by 540 in Chinese. The popup measured 356 by 205 and 250 by 144
  pixels respectively. The two views kept it above and left of the
  current swatch without clipping text or separating the random action.
- In each view two random picks, a preset, hex input, a single red step,
  a hue change and a drag all reached the host's member row. The step
  changed red from 32 to 33 with green 48, blue 96 and alpha 128 intact.
  While dragging, local RGB and hex changed together and the host still
  showed `#21606080`. Dragging out over Random and releasing committed
  `#00000080`. A separate outside click only closed the panel. Reopening
  the window preserved the result and discarded the popup.
- Fourteen guest updates matched fourteen host receipts. Neither client
  logged a warning or error during the case. Focus loss and Escape were
  reviewed in source only. The test did not take desktop focus.
  The solution built cleanly. All 1,008 focused tests, 948 repository
  checks and the changed-file format check passed.
