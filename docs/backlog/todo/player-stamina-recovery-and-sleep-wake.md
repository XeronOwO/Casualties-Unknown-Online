# Player recovery rate and voluntary waking

- Status: Todo
- Priority: Medium
- Source: 2026-12-20 follow-up.

## Design

Add a synchronized online setting for player stamina recovery rate. Its
default is `1.0`; larger values recover stamina faster. Apply it consistently
to the player's applicable recovery states, including sleep and
unconsciousness, without multiplying a recovery path twice or changing world
simulation speed. Choose and document a finite, positive supported range so
live configuration and gamerule input cannot produce stalled or runaway
recovery. Include this setting in the online configuration, live sync and
gamerule command surface; a change takes effect in the current run.

As an optional extension of this ticket, assess and add a sleep view that
shows which members are asleep and which are awake, with a voluntary wake
action. A separate host-controlled online setting governs voluntary waking;
it can be changed during a run, synchronized live, and controlled through a
gamerule like the recovery rate. When waking is disabled, show a brief
floating explanation. Forced sleep, including mushroom-tail and
sleep-medication effects, can never be ended by the voluntary action,
regardless of that setting. Keep forced and voluntary sleep distinguishable
in the state model and ensure the roster and wake result stay consistent
across peers. If this view needs substantially more work than the recovery
setting, keep it separately scoped within this ticket and do not delay the
recovery-rate feature.

## Verification

1. Verify default `1.0`, a faster rate, live changes, reconnect and late-join
   synchronization, gamerule parsing, and rejection of zero, negative,
   non-finite and out-of-range values.
2. Measure the same recovery states at multiple rates, including sleep and
   unconsciousness. Confirm only the intended stamina recovery changes and
   that no path applies the multiplier twice.
3. If the optional sleep view is implemented, check its member states and
   voluntary wake action on both peers. Test waking enabled and disabled,
   host setting changes during sleep, mushroom-tail sleep and medication
   sleep. Forced sleepers must remain asleep, and denied wake attempts must
   explain whether the setting or forced sleep prevents waking.
