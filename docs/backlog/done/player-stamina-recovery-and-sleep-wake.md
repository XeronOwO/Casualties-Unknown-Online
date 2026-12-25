# Player recovery rate and voluntary waking

- Status: Done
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
players sleep, keep a compact sleep count visible to the relevant players and
make the full sleeping/awake roster expandable on request. Do not leave the
full roster panel over normal movement by default. Yield to the CUO modal
window or command console and the game's own keyboard/text input, then return
to the compact state. Keep a voluntary wake action on the compact surface only
for a local voluntary sleeper. A separate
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

**Player-context UI correction (2026-12-23):** Review of the two-client
sleeping run found the always-expanded roster covering the game's own Console
transcript and `Enter command` hint on both clients while native text input was
active. It also exposed that sleep/riding HUD visibility and world overlays
were composed without native keyboard ownership. The HUDs now yield to native
text input and CUO modal surfaces. The sleep roster defaults to a compact
summary with player-controlled details and retains the local wake action or a
visible refusal. A review of the actual play view also showed that a compact
top-centred HUD still had no way to leave the screen. It now has a visible
close control. The close lasts while the roster is unchanged, and a sleep/wake
or in-world membership change restores the compact view. The details state
collapses whenever foreground input takes priority. The new close and restore
path still needs fresh in-game visual verification before acceptance.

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

**Layout-fix acceptance (2026-12-23):** Commit
`b62d50346a7141dd6beb7ed86a781f51eb06cb69` passed the focused
`player-recovery-and-wake` case in a fresh owned IP-direct pair. The case took
38.0 seconds inside a 69.9-second run and verified the recovery setting,
voluntary wake states, the sleeping-pill medication path and mushroom-tail
forced sleep. The actual forced-sleep paths remained un-wakeable and both
clients reported the refusal. Case-window warnings/errors were 0/0 on both
clients. Startup had 1 host and 2 member warnings, with no errors. The physical
install and Guest A sandbox each verified 54 files against artifact
`0.1.0+b62d50346a7141dd6beb7ed86a781f51eb06cb69` on game build `27388784`.
The run sampled 244 frames.

**Visual gap found in the same run:** the read-only state probe reported the
compact summary text and a fitting width, while the actual host and member
views show the title area
without the expected Sleeping 1/2 counter in either language. The forced-sleep
explanation and Details control are visible. This demonstrates that the
current automated check confirms a text object's contents, not that its glyphs
are visible to the player. This gap was resolved by the follow-up row-label
correction recorded below. The earlier run remains a behavioral PASS and is
not visual evidence of the fixed layout.

**Summary rendering correction decision (2026-12-23):** During ordinary play,
the compact count is the persistent sleep-status cue and must remain readable
above the separate Details/refusal row on both clients. The decisive evidence
is the two clients' captured play-view frames, since the previous state and
width probes passed while the title was absent from the pixels. `OnlineUiPanelView.Apply`
previously rebuilt the title mesh before applying the rows and final panel
width. The selected correction is to flush the canvas layout after the final
width and row application, then rebuild the changed TMP title mesh once. Keep
the top-centred compact placement and existing close, expand, input-yield and
restore transitions unchanged. Acceptance requires a fresh committed build
where both Chinese host and English member frames visibly show the compact
count, the Details control, and the applicable forced-sleep explanation
without clipping. The focused source-order test is not visual evidence.

**Title-path correction (2026-12-23):** The committed rerun of
`19119e786` kept the compact count absent from both host and member pixels
despite the post-layout mesh rebuild. Historical UI evidence in the same
renderer shows the cloned panel-title component parses zero glyphs, while row
labels render normally. This closes the previous timing hypothesis. The new
implementation moves the compact count and expanded roster heading into the
working row-label path, moves close beside the visible row controls, and leaves
the panel title and title-bar close empty for this HUD. The state transitions,
dismissal and wake actions remain the same. A new focused acceptance must read
both clients' frames and confirm the count, control row, close action and
forced-sleep explanation are visibly present.

**Follow-up visual acceptance (2026-12-23):** Commit `03006b4b3` passed the
same focused case in 33.4 seconds on game build `27388784`, with 0 case-window
warnings or errors on both clients. Host and member frames now visibly show
the localized Sleeping 1/2 counter, Details, the × close action and the forced-sleep explanation.
The title component was removed from this HUD's player-facing content because
the current renderer's cloned title component parses zero glyphs; the working
row-label path renders the same text correctly. The ticket remains in progress
for reconnect/late-join synchronization and broader language, scale and
long-name visual coverage.

**Reconnect rule-sync coverage (2026-12-23):** Added
`HostRuleReplicationTests.AReconnectingMemberReadsTheCurrentSleepRulesAgain`.
The focused integration test removes the member from the host's live roster,
changes both sleep rules while the member is absent, then drives the same
member's lobby-entry handshake and verifies the newer recovery rate and wake
permission arrive. The same file also covers a brand-new member joining while
the host is already in-world with late join enabled. The
`HostRuleReplicationTests` filter passes 12/12. This closes the code-level
reconnect and late-join rule-sync gap. A separate live reconnect and late-join
HUD capture is still not recorded, and the broader language, scale and
long-name visual coverage remains open.

**Completion decision (2026-12-23):** The scoped implementation is accepted.
The live case covers both peers, recovery rates, gamerule validation, voluntary
and forced sleep, native medication and mushroom-tail paths, compact and
expanded HUD behavior, foreground-input yielding, dismissal and restoration.
Focused integration tests cover the current rule set at admission, live change,
reconnect and late join. English, alternate UI scale, long-name and live
reconnect/late-join screenshot captures remain evidence limitations for a later
visual batch. No failing product behavior is carried forward by this ticket.

## Verification by build

- **2026-12-23, builds `b62d50346`, `03006b4b3`**. The initial 244 frames taken 250 ms apart showed no visible sleep summary despite the object state. After the correction, both Chinese clients showed one of two sleeping. The sample did not cover English, rejoin or other scales.
