# Profile a live game even when the main thread stops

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

## Run sheet

- [x] Exercise a blocked call and a busy loop on the game's Mono without any frame updates.
- [x] Implement and test manual segments, repeated stalls, recovery, shutdown and failures.
- [x] Read complete and interrupted traces with Perfetto Trace Processor.
- [x] Verify the compact stop action, automatic rearming and translated console details.
- [x] Exercise local controls and check monitoring cost, deployment, tests and documentation.

## Verification on 2026-12-31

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
