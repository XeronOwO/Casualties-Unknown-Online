# Movement in restored worlds

- Status: Todo
- Priority: High
- Playtest: 2026-12-26 / Issue 12a

## Design

[Saves and recovery](../../design/cross-cutting/saves-and-recovery.md) in `docs/design/cross-cutting/saves-and-recovery.md`.

## Expected outcome

After the host saves, exits the game and reopens a populated world, movement sometimes stutters. Compare both peers and distinguish simulation, presentation and network delays. The separate permission loss belongs with remembered cheat grants.

## Run sheet

- [ ] Correlate the two timelines and reproduce with a disposable dense world before and after a full restart.
- [ ] Measure frame spikes and relevant work during movement. Check item visibility, interaction and persistence after the fix.
