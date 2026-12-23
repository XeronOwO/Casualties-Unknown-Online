# Player recovery rate and voluntary waking

- Status: In progress
- Priority: Medium
- Source: 2026-12-20 follow-up.

## Design

Read `docs/design/mechanics/sleep.md` for sleep and forced-sleep boundaries,
and `docs/design/model/authority-and-judgement.md` for ownership of live
settings and their synchronized effects.

Add a synchronized online setting for player energy recovery rate. Its
default is `1.0`; larger values recover energy faster. Apply it at the
single native energy-recovery term for sleep and unconsciousness, preserving
sleep quality and wake thresholds. Do not scale awake energy drain, physical
stamina, or world simulation speed. Choose and document a finite, positive supported range so
live configuration and gamerule input cannot produce stalled or runaway
recovery. Include this setting in the online configuration, live sync and
gamerule command surface; a change takes effect in the current run.

Add a dedicated sleep interface that appears in the sleep context without
requiring anyone to open the general Online UI. Whenever one or more living
players sleep, make the sleeping/awake roster visible to the relevant players;
show a voluntary wake action only to a local voluntary sleeper. A separate
host-controlled online setting governs voluntary waking; it can be changed
during a run, synchronized live, and controlled through a gamerule like the
recovery rate. When waking is disabled, show a clear explanation in the sleep
interface and do not offer an action that appears enabled. Forced sleep,
including mushroom-tail and sleep-medication effects, can never be ended by
the voluntary action, regardless of that setting. Keep forced and voluntary
sleep distinguishable in the state model and ensure the roster and wake result
stay consistent across peers. Do not put sleep controls or the sleep roster on
the Players page.

## Verification

1. Verify default `1.0`, a faster rate, live changes, reconnect and late-join
   synchronization, gamerule parsing, and rejection of zero, negative,
   non-finite and out-of-range values.
2. Measure the same recovery states at multiple rates, including sleep and
   unconsciousness. Confirm only the intended energy recovery changes and
   that no path applies the multiplier twice.
3. Check the independent sleep interface and its member states on both peers.
   Test waking enabled and disabled, host setting changes during sleep,
   mushroom-tail sleep and medication sleep. Forced sleepers must remain
   asleep, and disabled/forced states must explain why waking is unavailable.

## Live Evidence

**2026-12-21 development run:** Build
`0.1.0+206a7b204710ba8c5f08c158c6d0f7e845338d03-dirty` passed
`player-recovery-and-wake` in a fresh IP-direct pair. The case verified the
default recovery rate `1`, live changes to `2.5` and back, invalid gamerule
rejection, host-to-member synchronization, both sides' independent sleep HUD,
voluntary wake allowed and denied, and refusal to wake a forced-sleep fixture.
The case used Acceptance VirtualInput to click the enabled wake button. Both
clients reported 0 warnings and 0 errors in the case window. A Win32 window
capture confirmed the disabled HUD visibly lists the sleeper and explains the
host restriction without opening the Online UI.

The forced-sleep case directly set the game's forced-sleep state in a
controlled fixture; it did not exercise the actual sleeping-pill consumption
flow or a mushroom-tail encounter. Those native-source scenarios remain the
last live verification gap before this ticket can be marked done.

**Current-build rerun (2026-12-23):** Artifact
`0.1.0+33e6490edf837a7850c254ac865cd328780b93ee` on game build `27388784`
passed `player-recovery-and-wake` in 22.0 seconds after a fresh owned pair
setup. The run verified recovery-rate values and live replication, invalid
rate refusals, the independent sleep HUD for host and member, enabled and
disabled voluntary wake, and the forced-sleep refusal. The case had 0 host
and 0 member warnings or errors. Startup outside the case window had 1 host
warning and 2 member warnings, with no errors. The earlier probe failure was
an acceptance reflection mismatch against an explicit `ISleepPatchPort`
implementation and was fixed in the recipe before this run.

The native sleeping-pill and mushroom-tail trigger paths remain unverified.
The ticket stays in progress until at least one real medication or effect
source is driven through the game and the independent HUD still distinguishes
it from a voluntary nap.
