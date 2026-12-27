# Continuous item updates

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md)

## Observations on `97b841330`

In about four seconds the host broadcast 412 heavy drill changes. A single injection in about 1.7 seconds produced 159 delivery steps on the operator and 159 applications and immediate body reports on the recipient. The counts match. They suggest avoidable processing, not duplicate treatment.

## Player outcome

A held tool keeps its native attack rhythm, sound and last charge
when the player stops or drops it. Cooldown alone cannot spend
charge. Treatment reaches the patient increment by increment, even
if interrupted. The patient judges each effect and the operator
keeps the actual remainder. Repeated input should not produce extra
world changes or rebuild a second player's inventory without cause.

## Run sheet

- [x] Measure bytes, game-thread cost, clone work and log volume for continuous actions. Distinguish native simulation ticks from changes a recipient needs.
- [x] Reduce redundant work where confirmed. Preserve dose totals, partial interruptions, final condition, feedback and owner judgments at different frame rates.

## Measurement and changes

The held-button loop invokes the native action during cooldown. A
drill can also swing through air without spending charge. Bound
automatic items now skip a report only when a comparison across the
action finds exactly the same state. The comparison includes tiny
liquid and component deltas, identity and slot. Content-bearing items
and blueprint unlocks keep their ordinary paths. The final stroke
can overdraw the battery before native decay clamps it. The report
uses the same zero lower bound. Local items never need a remote
clone update on their owner.

Each accepted injection increment still reaches the patient's
native effect. Some effects depend on the number of applications.
The host omits the patient's stale body from progress. Both sides
send full reports on the first increment and termination, including
cancellation, and keep normal reports in between. A partial dose
stays committed.

Use `tool-sounds` and `medical-injection` on a fresh owned direct pair.
Both clients verified 375 targets on `0.1.0+bf3f8923f-dirty`. SHA-256
prefixes identify each plugin build. Stopwatch readings cover the
synchronous game-thread calls and their writes. Observer counts
measure clone notifications over the probe, including any concurrent
refresh. These samples are not frame-rate estimates.

On `34F337A28ABA`, 120 cooldown calls cost 35.02 ms and 61,006
bytes as host or 10.25 ms and 34,403 bytes as member. Each sent
120 frames and triggered 120 observer notifications without spending
charge. On `49CE72AAFAB0`, 40 half-unit increments plus completion
fell from 122 frames, 71,400 bytes and 53.66 ms to 83 frames,
13,265 bytes and 35.23 ms. Both treatments committed 20 each.
The immediate and timed effects reached only the patient and the
second syringe reached zero in both the scene and the item table.
Across those two treatments the immediate body reports went from
44 to 4 on the host and 42 to 4 on the member. Medical operation
log lines went from 93 to 13 and 42 to 2 respectively. The second
fixture retried a refused start before any liquid was consumed.

In intermediate runs the member's motor could start twice during
spin-up. A 270 ms frame also dropped the listener from 0.346 gain
to silence at once. A frame crossing an active stroke's deadline
now lets held input renew it before shutdown. A stalled frame can
advance the audible fade by at most 100 ms. The test now drains
the last charge on a real hit, since writing zero directly skipped
publication and exactly matching a floating-point cost could leave
a tiny positive remainder.

On `7DDA34086269` the same cooldown probes cost 4.45 and 4.73 ms
and sent zero bytes and zero frames. The observers saw one and
zero snapshot notifications. Across the tool case the host and
member logged zero and one drill use respectively, down from 294
and 279. The member's one use was the final hit. Both measured
zero native and judged charge. The member crossed a simulated 310 ms
frame while starting. Both sides had one voice and one start, then
50 and 68 fade frames on depletion. Release, hand switch, drop,
laser drill, cutter and pickaxe also passed. Two empty registration
warnings followed clearing the member's hands. No in-case errors.
These are source measurements with a muted listener.

The solution built cleanly and 1,835 focused tests passed. Sequences
of 30, 60 and 120 increments cover exact dose totals and stock at
completion and interruption. These vary step count, without claiming
a hardware frame-rate benchmark. All 948 normative gates and the
scoped format check passed.
