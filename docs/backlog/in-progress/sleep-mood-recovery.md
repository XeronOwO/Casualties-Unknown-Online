# Mood recovery during sleep

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Additional sleep rule

## Design

[Sleep mechanics](../../design/mechanics/sleep.md) in `docs/design/mechanics/sleep.md`.

## Expected outcome

A player resting with low mood should recover mood at the same relative rate as energy.
Faster energy recovery should not cut short the benefit of sleeping. Use the existing
host multiplier for ordinary and effect-driven sleep, including repeated naps induced
by mushroom tails. Keep normal wake conditions and the native recovery limit.

## Baseline

In game build `27388784`, `Body` moves mood toward neutral during sleep. It separately
normalizes mood once a second, even while awake. Isolate the sleep benefit when
comparing rates. The displayed value also reflects pain, hunger and other effects.

## Run sheet

- [ ] Compare the sleep contribution at default, reduced and accelerated rates on the host and guest. Change the rule during sleep and check that each body applies it once.
- [ ] Exercise ordinary sleep and repeated forced naps, including mushroom tails and sleeping pills. Check the approach to neutral and the end of each nap.
- [ ] Keep awake changes, unrelated effects, non-sleep unconsciousness and positive mood decay at their native rates. Explain the shared multiplier in both languages.
