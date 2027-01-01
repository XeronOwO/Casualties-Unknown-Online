# World modifiers

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 7, 8

## Design

Make modifier changes reversible and place notices in the lower screen area.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Run sheet

- [ ] Check every bottom-layer modifier accessible from commands. Enabling and disabling a modifier must update live effects on both peers. Include solar flares and verify that a disabled effect stops affecting play.

- [ ] Compare with the native notification position. Keep the notice below centre at different resolutions and UI scales. Check repeated changes and transitions.

- [ ] Compare the cells flooded by the same modifier on host, guest and late join. In a Paradise session on `06d83e0dd` the two water counts started at 11,180 and 11,323 and reached 108,375 and 116,404. Both modifiers were active. The command forwards its arguments, while native placement picks random coordinates locally. Separate pre-existing fluid differences and simulation time from any divergence in initial placement.
