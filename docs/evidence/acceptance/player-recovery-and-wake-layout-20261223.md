# Player recovery and sleep HUD layout acceptance

- Date: 2026-12-23
- Commit: `b62d50346a7141dd6beb7ed86a781f51eb06cb69`
- Game build: `27388784`
- Delivered artifact: `0.1.0+b62d50346a7141dd6beb7ed86a781f51eb06cb69`
- Local run: `.acceptance/sleep-hud-layout-fix-20261223-b62d50346`
- Selection: `player-recovery-and-wake`
- Pair: fresh, owned IP-direct host and member

## Behavioral result

The selected case passed in 38.0 seconds inside a 69.9-second run. It covered
the recovery-rate default and live updates, invalid gamerule values, member
replication, voluntary wake allowed and denied, medication-triggered forced
sleep, mushroom-tail forced sleep, and refusal to wake either forced sleeper.
Both clients had 0 warnings and 0 errors in the case window. Outside the case
window the host had 1 warning and the member had 2 warnings, with no errors.
The run captured 244 frames at a 250 ms interval.

The physical game install and the Steam1 sandbox both passed the 54-file
deployment hash check for this commit. The sandbox preserved four additional
Pinyin module files.

## Player-visible result and limit

The host and member captures `host-108.png`, `guest-107.png` and
`guest-108.png` visibly show the Details control and the forced-sleep
explanation. They do not show the compact sleeping count in the title area,
although `sleep-hud-state` reports the expected summary string and says its
measured width fits. The live assertion therefore proves the model and text
object state, while the frames show the summary is not visibly rendered. The
HUD summary remains an open player-facing defect. Do not treat this run as
visual acceptance of the summary or close the ticket.

The captures include the acceptance host/member marker added by the harness.
They are useful for the HUD's visible state and layout, while they are not a
clean measure of the untouched game scene's overall visual balance.
