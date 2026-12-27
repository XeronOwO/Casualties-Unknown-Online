# Mood recovery during sleep

- Status: Done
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

The player uses the same sleep controls as before. Changing the
existing rule during a nap affects the next recovery step after
the update arrives. Compare the step inside `Body.HandleBody`
with the game's own normalization rate. Scale only the distance
a negative base mood can travel toward zero. Leave medication,
the once-per-second adjustment and all other writes alone.

- [x] Compare the sleep contribution at default, reduced and accelerated rates on the host and guest. Change the rule during sleep and check that each body applies it once.
- [x] Exercise ordinary sleep and repeated forced naps, including mushroom tails and sleeping pills. Check the approach to neutral and the end of each nap.
- [x] Keep awake changes, unrelated effects, non-sleep unconsciousness and positive mood decay at their native rates. Explain the shared multiplier in both languages.

## Result

In build `27388784` the only sleep-specific step toward neutral
is in `Body.HandleBody`. The energy hook alone missed that step.
The adapter now applies the live rate there on the same bodies
as energy, without changing the sleep-quality factor. The shared
setting, its hover help and both configuration references explain
the distinction. No wire or profile fields changed.

`SleepRecoveryPatchTests` failed before the change and verified the
two call sites and the rest of the original instructions afterward.
The solution built with no warnings. All 1,188 focused tests passed.

Run `player-recovery-and-wake` over IP. Both clients loaded
`0.1.0+a875505fd246f6ba6ed8e01cba295ffc1b4a3cba-dirty`
(adapter SHA-256 prefix `FA7E86004A3F`, plugin `2DAA729958E5`)
and verified 375 patch targets. With one teammate awake, start
a wound-panel nap on each client in turn. Set the rule to 0.5,
2.5 and 1 within each nap. The fixture advances isolated native
body steps with controlled inputs so periodic normalization cannot
enter the measurement. It tests the neutral cap separately from
the rate, as a fast-forwarded step can reach zero in one frame.

Both owners measured 0.5, 2.5 and 1 for both benefits within
0.001 of the configured rate. Positive mood returned toward
neutral at 1x. Low mood stopped at zero. Neither the healthy
awake control nor unconsciousness without sleep gained the sleep
benefit. The guest used sleeping pills and a mushroom tail,
then slept again under the remaining mushroom effect. All three
naps measured 2.5x and ended at the native energy threshold in the fixture.
The initial pill and mushroom naps both refused early waking.
The immediate mushroom bonus remained 12. The two-player HUD
and voluntary wake checks also passed. There were no warnings
or errors on either side during the case.
