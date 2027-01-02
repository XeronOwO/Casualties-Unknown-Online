# Observability: what a run leaves behind

What every path must leave in the logs, what a player reads on screen, and what a run can be proved from afterwards.

## What it is for

A defect in co-op is invisible until someone can see the two clients' own accounts of the same moment. Observability is
therefore a property of the design: a key path that leaves no trace is unfinished, and one pass of logging must be
enough to reconstruct what happened.

## Rules

Measure repeated actions at the point where native input becomes network work. In `tool-sounds`, the cooldown
probe counts writes, encoded bytes, synchronous game-thread time and remote snapshot notifications. Automatic tools
run their native action on every input. Only an identical bound result can skip publication. Compare charge and
component values exactly because one hit can cost less than the normal reconciliation tolerance. In `medical-injection`,
measure the whole dose and its terminal report. Keep the first increment and terminal result visible in normal logs.

- Every key path and logical branch is observable: the branch, the state, the identities involved, the input and the
  result. A healthy hot path's per-event detail belongs at Debug or Trace. A failure's severity is not lowered just
  because it repeats; an invariant rejection that floods the log is evidence of a recurring defect, not a reason to
  hide the warning.
- A refusal is never silent: the client that refused logs why and the player reads a line.
- Logs are a diagnostic channel: always one language, never a player-facing surface, and never the place a player's
  answer lives.
- `Information` is the default level for ordinary play. At that level, concise context and outcomes must help narrow a
  problem to the affected subsystem, peer or operation. Summarise expected high-volume streams with a sample and an
  accumulated count; keep per-event detail available at Debug or Trace for players who opt into deeper test logging.
- During online play, `FrameGap` reports each update interval of at least 100 ms when updates resume.
  Compare the time spent inside the CUO update, packet handlers,
  the costliest message type and collection count. The interval includes native and external work.
  Neither a collection nor a nearby log entry proves what stalled a frame.
- For a freeze or sustained frame loss, [record a local profile](../../en/reference/logs.md#record-a-stall).
  A worker watches monotonic Update heartbeats. New installations monitor by default.
  Use a ten-second threshold during the first render and while the world is generating.
  At other times use the configured threshold (two continuous seconds by default).
  Short hitches remain log-only.
- The same worker measures foreground Update progress per second. Start after three consecutive
  slow intervals. Defaults are below 24 FPS or at least 50% down from the median of the last
  5–15 healthy readings. Zero disables that test. Exclude loading and reset on a change of
  focus, world presence, frame cap or vertical sync. The game applies its own cap and vertical
  sync in `reversing/build-27388784/Assembly-CSharp/Settings.cs:67–84`. Read those settings
  without changing them. With vertical sync off, cap the absolute threshold at 80% of an
  explicit target. Retain resource history across these changes and discard unrelated FPS history.
  Save after two healthy readings or 30 seconds of slow updates. A stopped or timed-out episode
  remains suppressed until recovery. A subsequent freeze can still start a recording.
- While armed the worker retains 50 readings at roughly 10 Hz.
  On an automatic or manual start it samples managed thread stacks and Windows resource counters,
  waiting 50 ms between rounds. Mono's all-thread unwinder can crash the player during generation.
  Before a scene load or regeneration, finish the current walk and prevent new ones. Keep CPU,
  memory, GC and heartbeat readings in the same Perfetto file and mark the gap in stack coverage.
  Resume walks after a full frame in a stable menu or world. A load that never finishes still has
  an independent watchdog and stop control.
  Intern each method and stack before its first use and flush every round. Keep earlier samples
  readable without shutdown, an index or a second file. A manual segment owns the writer until
  stopped. Stopping a freeze recording suppresses just that heartbeat. Recheck free space at
  start and every 64 rounds. Below 128 MiB or on failure, disarm and report without deleting files.
- Bound normal volume at its source: aggregate expected repetition and avoid per-frame file writes. Do not impose a
  hard write cap or suppress or demote a meaningful warning/error solely to control volume. Fix the repeated invalid
  state or faulty producer while retaining its diagnostic signal.
- **A refused send is one aggregate line per window, never one per attempt.** `Runtime/Networking/PeerSendRefusalPolicy.cs`
  gates a congested peer (`k_EResultLimitExceeded`) behind a doubling delay from `250 ms` to `2 s`, allows one attempt after
  it, and clears the episode on success; what it asks the caller to log is "the first refusal of an episode, one aggregate per
  report window while it lasts, its recovery, and the stall escalation (every attempt refused for 30 s)" — because "a refused
  send can never produce one log line per attempt, which is the defect this policy removes".
- A player-facing status line and the log line for the same event answer different readers, and both exist.
- **A per-player run statistic is a fact of the character, and its owner counts it.** The death count is the
  game's own `Body.alive` edge on the client that owns the body (`Body.alive` is `brainHealth > 0f`,
  `reversing/release-1.0.2/Assembly-CSharp/Body.cs:207-216`), it rides the character snapshot
  (`CharacterDataMsg.Deaths`) so the cut, a continue and a reconnect carry it, and `/deaths` reads it back —
  the member's own count from its capture, the host's view of a member from the stored report. Nothing is
  inferred from damage, and a spawn, a restore and a world entry are never deaths. A new character starts at zero whether its supplies come from the game, from CUO, or are disabled. A restored character and a surviving body on descent keep their own count.
- **Only the separately installed acceptance plug-in may shape the IP-direct link.** `CasualtiesUnknownOnline.Acceptance/NetConditionsFixture.cs`
  is armed by the test recipe. It delays outbound payloads by `LatencyMs` (± `JitterMs`) and suppresses `LossPercent` of
  the unreliable payloads. It does not suppress reliable payloads and keeps queued sends in per-peer order. The
  player package has no shaper; the fixture never puts its profile on the wire or in player configuration. A case's
  evidence must name the profile — "the item landed at 150 ms and 20% loss" is a different claim from "the item landed".

## Who judges

The client that took the action logs it and shows it to its player; the host logs its own decisions. A log line is never a verdict about another client.

## What travels

A status line's key and values, and the log's own structured values; nothing a player reads is sent as a sentence.

## What a run leaves

| Trace | What it answers |
|---|---|
| the host's log | what the host decided, in order, with identities |
| each member's log | what that client saw, sent and applied |
| status lines on screen | what the player was told at the moment it happened |
| the acceptance record | which rows a run judged, with the frames and captures it read |

## What is never recorded

Machine paths, credentials, another player's personal identifiers beyond what the session itself needs, and any value
that would let a log leak a player's environment.

## Records

[Live profiling](../../backlog/done/play-session-profiler.md) records the triggers and recovery checks.
`../../en/reference/logs.md` (the human reference for the log channels), the log-volume and documentation gates in
`../../evidence/normative-gates.md`.

The 2026-12-20 logging review called for useful summaries at Information level, with detailed
diagnostics available through Debug and Trace. Preserve actionable warnings and errors.

`milestone-net-death-02` on game `26666273`, Release `f633fdfd7`, reproduced a new living member reporting the previous character's one death before network shaping. The game had already supplied the new body; `StartingSupplyCoordinator` had reset the counter only when CUO granted supplies. The fix resets it in each confirmed new-character branch, not on restore.

`milestone-death-fixed-03` on Release `0.1.0+02f117c46309733599befed34516a347dff39989` (ZIP SHA-256 `084C763EA72DF2C7D2734DBCF154A2ADE0F922B4997742163A994354CF6FA779`) passed `late-layer-switches`, `player-deaths` and `net-conditions`. The count stayed at one through Continue; a separate, living new character read zero. With both IP clients set to 150 ms one-way and 20% unreliable loss, the host read that character's first death about 0.9 s after the staged native death. Both clients stayed in the run and both profiles were cleared. The batch took 101.0 s, or 112.7 s through cleanup, with zero client errors (19 host, 92 member warnings). This measures IP shaping, not Steam packet loss.

## Gaps

- The per-subsystem list of stable log prefixes, and which of them a run's acceptance may rely on, is not recorded here
  yet; it belongs on this page once collected.
