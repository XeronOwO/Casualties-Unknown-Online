# Profile gameplay through slow frames and freezes

- Status: Done
- Priority: High

## Design

[Observability](../../design/cross-cutting/observability.md) in `docs/design/cross-cutting/observability.md`.

A player can record a stretch of ordinary play and stop when the action is over.
A local watchdog is on by default and the player can adjust its threshold.
The player can leave the settings page and keep playing. Record each stall
separately, stop when updates resume and watch for the next stall. Neither
mode needs input from the other players or changes their settings.

Use the same preferences on either side of a session and from the main menu.
Keep manual recording transient. Use a two-second threshold during ordinary play. Short hitches produce no recording or prompt.
Allow ten seconds on the first render and during world generation.
Preserve the player's switch and threshold across launches.
Keep a short history of resource counters while armed. During a capture,
sample managed call stacks independently of game updates, including blocked
calls in other mods and work on other managed threads. Record CPU time and
memory alongside them. Use Perfetto's native trace format and
callstack flamegraph. A partially written last packet must leave earlier
samples usable after a crash or forced exit. Flush each observation
independently, without waiting for a final index or the next game frame.
Keep reports local and omit file paths, argument values, player details and raw memory.

Keep the live notice small and let the player end just the current capture.
A hung game cannot repaint or accept a click, so provide an independent
stop action while the main thread is stuck. Retain all complete samples
and avoid restarting on the same freeze. Explain the trigger, automatic
recovery, measured sampling cost, local file and opt-out in console history.

## Sustained frame loss

A mod can make every update expensive without ever stopping the game.
The original detector compared the time since one update with the freeze
threshold. A continuous 15 FPS stream never reached two seconds. Preserve
that independent freeze path and also measure progress across updates.

- Watch for three slow one-second intervals in a row. Either a rate below
  24 FPS or a drop of at least half from normal qualifies by default.
  Learn normal from the median of up to 15 healthy intervals after five
  observations. Keep the reference fixed through a slowdown. An already
  slow start needs no reference to qualify for the absolute test.
- Use each player's own foreground updates. Separate menus from worlds,
  skip generation and reset on focus or pacing changes. Allow headroom
  below an intentional game cap. Keep both limits configurable locally.
- Save a single recording after two healthy intervals or 30 seconds of
  ongoing slow play. A stop or timeout must not repeatedly open new files
  during the same problem. Keep independent freeze detection and manual
  control. Explain the trigger in the console and preserve rate history in
  the trace so a report can distinguish a slowdown from a full stop.

### Focused game checks

Use the acceptance-only `profile-pacing` recipe on an isolated client. Its
frame limiter changes the actual time between updates. It can report a
foreground game to this detector alone, without taking desktop focus.

- Machine checks. Expect no FPS profile in the background or at a declared
  15 FPS cap. At a sustained 15 FPS without the cap, expect one local trace.
  Restore pacing and verify recovery. Learn a high rate, then drop by more
  than half while staying above 24 FPS. Stop the segment, check for repeats
  while still slow, and restore the native pacing using `clear`.
- Visual and input checks. Read the new settings and stop a recording via
  in-game controls. Check the console explanation and the resulting file.

## Run sheet

- [x] Exercise steady, capped, background, loading, intermittent and sustained rates.
- [x] Check both triggers, recovery, opt-out, stop, file contents and a subsequent incident.
- [x] Verify the changed build and localized controls, then reconcile the references.
- [x] Exercise a blocked call and a busy loop on the game's Mono without any frame updates.
- [x] Implement and test manual segments, repeated stalls, recovery, shutdown and failures.
- [x] Read complete and interrupted traces with Perfetto Trace Processor.
- [x] Verify the compact stop action, automatic rearming and translated console details.
- [x] Exercise local controls and check monitoring cost, deployment, tests and documentation.

## Sustained frame loss verification on 2026-12-31

The original loop failed to start a recording through six seconds of
70 ms updates. After the change, the same test saved one trace on recovery.
`ProfileFrameRateTests` covers the median, the threshold boundaries, an
isolated outlier, caps, focus, loading, long gaps, timeouts and rearming.
`PlayProfileTests` drives the watchdog and checks the resulting packets.

The Windows Debug acceptance builds both reported
`0.1.0+7826e2b9da87a9725075c0aad114f528955c49c2-dirty`. The deployment check
matched 65 files and the game verified 382 patch targets. The pacing fixture
drove actual updates using Unity's frame limiter. It simulated foreground
status and the cap visible to the detector without activating a window.

- On the menu build (plugin and Runtime SHA-256 prefixes `0B199E83305C`
  and `F4147386062C`), run `profile-pacing` with `fps=15` in modes
  `background`, `cap` and `slow` for at least five seconds each.
  Only the third started recording. Switching back to 120 FPS saved
  81 rounds. Wait for a baseline, then use 42 FPS. The console reported
  the 120 to 42 FPS change. A pointer click on Stop in Preferences ended
  the recording at 51 rounds. It stayed stopped at 42 FPS.
- In English, changing the floor and drop fields to 20 and 55 wrote both
  settings. After learning 120 FPS again, 33 FPS produced one 595-round
  recording that ended automatically after 30 seconds. Remaining at that
  rate did not start another recording. With monitoring disabled, 15 FPS
  produced no automatic file and manual start and stop saved 287 rounds.
  The compact control and console were legible in both languages.
- The first trace included a preceding cap's median. The final build keeps
  the preceding resource counters and discards FPS readings from other
  pacing contexts. The start and stop buttons now share a fixed width.
  On this build (plugin `90F442482C46`, Runtime `DBD91883FC61`, Game
  Adapter `1887D4DF18BA`), entering a fresh IP host world ended the menu
  recording. Holding a 15 FPS cap did not trigger. At 15 FPS in `slow`
  mode, the capture had no stale median and ended on recovery with 102
  rounds. After returning to a target of 100 FPS, the measured median was
  98. Switching to 37 FPS triggered above the floor. A pointer click on the
  HUD stopped that segment at 55 rounds without a restart during low FPS.
  At 1280 × 770 the control cleared latency and depth, and the preference
  rows stayed in place. Both runs used `clear` and restored the original
  configuration. The world run had two example-content warnings and no errors.
- Perfetto Trace Processor v60.0 read all seven files without import errors.
  Compare `Update rate` and `Typical update rate` in the counter tracks,
  the start and end markers in `slice` and `stack_sample` by thread. The
  world captures contained 51 and 34 main-thread samples. The background
  fixture exercises cadence and controls on one machine. It does not
  measure GPU presentation, identify a specific slow mod, or establish
  performance during a long multiplayer game.

The updated solution built without warnings. All 8,879 functional tests,
1,014 normative checks, the game's Mono smoke test and the formatting
check passed. After the live runs, the source inventory and Unity type
imports were corrected without changing the measured behavior.

## Original freeze verification on 2026-12-31

Passed on Windows x64 with the game's embedded Mono 6.13. Installed and
verified the Debug acceptance build of `0.1.0+6fb68e4d34f0fde49f806c9f14905acefad7a518-dirty`.
The final plugin, Runtime and Game Adapter SHA-256 prefixes were
`AFB238D32F79`, `13F634A36D3D` and `6D959D2B5A2C`, respectively.

- Launch an isolated IP host, start a world and use Online → Preferences →
  Performance recording. Normal startup and generation produced no automatic
  recording. Earlier trials with a uniform two-second threshold had recorded
  normal startup and world generation at roughly 2.5 and 2.7 seconds.
  With the loading guard, short gameplay gaps stayed below the threshold.
  On an earlier pass, switching monitoring off and back on and changing
  2,000 to 3,500 ms and back persisted each choice. At a deliberately low
  100 ms threshold the recorder produced 30 separate automatic segments.
  The console explained the trigger, cost, file location and opt-out.
- Start manually, close Preferences and click the small stop control below
  the launcher. On the final 1280 × 770 host, both Chinese and English labels
  fit without covering the network readout, depth gauge or session notice.
  The control disappeared after stopping. Perfetto Trace Processor v60.0
  read both files with zero import errors. The two segments contained 156
  and 78 rounds, with 141 and 66 main-thread stack samples. Stack capture
  averaged 0.83 and 0.78 ms per round and peaked at 7.67 and 2.25 ms.
  These times exclude writing and do not establish a frame-rate penalty.
  There were no game log errors. The two warnings were about example
  item and liquid declarations. The original configuration was restored.
- Run `tools/mono-smoke/Run.ps1` with the game directory. The blocked and busy
  callers both appeared in the profile without any main-thread updates.
  In a separate probe, dispatching a Windows notification click while the
  main thread was blocked ended just that segment and retained its file.
  Banner visibility depends on Windows notification settings.
- For an interrupted write, end the isolated blocked probe after its fifth
  flushed round. Query `stack_sample` by thread in Trace Processor and check
  the blocked caller in `stack_profile_frame`. All five main-thread samples
  survived. Removing 1, 7, 28 or 135 trailing bytes from separate copies
  left four main-thread samples and the caller in every case. In an early
  game run, looking up parameters on a Mono wrapper crashed the player.
  The file retained 23 rounds. The writer now avoids parameter metadata,
  and subsequent menu and world recordings completed without that crash.
- The solution passed 8,861 functional tests and 1,014 normative checks
  with no skips. Formatting passed. `PlayProfileTests` covers the trigger
  boundary, repeat stalls, stale stops, partial writes and writer failure.

The recorder is local to each process. The live check used a host only.
It does not measure a long multiplayer session or prove guest frame cost.
The flamegraph includes waits and omits native stacks. Counters describe
memory use without capturing individual objects. If the process or Mono
itself stops running, only previously written samples can survive.
