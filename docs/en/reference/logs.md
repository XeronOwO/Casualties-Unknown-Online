# Logs

[Documentation](../README.md) > [Reference](README.md) > Logs

---

**After this page** you know which file to open first, what a CUO line looks like, which setting raises
the detail, and the strings worth searching for. The commands that produce a deployment and run the
tests are in [Build, test and deploy the plugin](../contributing/build-and-test.md); what CUO logs at
each step is [How a world is saved](../internals/save-archive.md) and
[The life of a mod](../internals/mod-loading-lifecycle.md).

## The three channels

| File | Written by | What it answers |
|---|---|---|
| `BepInEx/LogOutput.log` | BepInEx itself: the chainloader, plugin load, and every CUO line that passes through the BepInEx sink | did the plugin load at all, and what happened before the CUO log existed |
| `BepInEx/logs/latest.log` | CUO's own rolling file log — the channel the `[Logging]` setting controls | what the session did: start-up, session and world events, mod discovery and handshake, warnings and errors |
| `BepInEx/CUO.log` | nothing today | the pre-rollover single-file log. If it exists it is compressed into `BepInEx/logs/` once at the next start-up and deleted; it is history, not a live channel |

- `latest.log` is appended to during a session (`FileShare.Read`, so an external tailer can follow it),
  and at the next start-up a non-empty previous file is compressed to
  `BepInEx/logs/<yyyy-MM-dd>-<n>.log.gz`. The date is the last time the previous file was written,
  in local time. Sessions that cross midnight use the day they ended. The number is the first
  unused one for that date.
- A failed compression leaves `latest.log` in place and the session appends to it, so a crash tail is
  never lost to a failed rotation.
- Logging never throws: a locked or unwritable directory disables the file sink instead of breaking the
  game.

## The line shape

`BepInEx/logs/latest.log` writes one line per entry:

```text
[Info   :Casualties Unknown: Online] [CasualtiesUnknownOnline.Plugin] Plugin CasualtiesUnknownOnline is loaded - build 0.1.0+<commit>.
```

- The level codes are `TRC`, `DBG`, `INF`, `WRN`, `ERR` and `CRT`.
- The original exception and stack trace follow the message. The game's Mono can use matching PDBs
  to show file names and line numbers. Check the method and its caller at the revision in the startup
  log. A line may point to a nearby statement or the end of a method. Release optimizations can omit frames.
- Pass the exception itself, as in `logger.LogError(ex, "Loading failed")`, rather than just `ex.Message`.
  If a frame ends in `:0`, check that the DLL and PDB are from the same build. Adding a PDB later
  cannot restore line numbers to a message Unity already forwarded as text.
- The third field is the logger's category, normally the class that logged the line, so a search for a
  class name narrows a file quickly.
- Unity's own errors are forwarded into this log: `Error`, `Exception` and `Assert` arrive at error
  level with a `[Unity:<Type>]` marker, and Unity warnings arrive at warning level with `[Unity]`.
  `[ERR]` lines carrying `[Unity:Exception]` are runtime exceptions raised on the Unity side.
- A mod's own lines carry its id: `[Mod:<id>] …`.
- Mod discovery is one line per mod — quoted from
  `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModRegistry.cs`:

```text
[Mods] discovered {Id} {Version} ({Mode}, permissions {Permissions}, namespace {Namespace}, binds {NativeBinding}) — {DisplayName}.
```

## What raises the detail

`[Logging] MinimumLevel` (default `Information`) sets the minimum level written to both sinks, and the
providers enforce it, so a change applies immediately without a restart. `Information` is the expected
normal-play level: its concise context and outcomes should help narrow a problem without writing every
healthy update. High-volume expected streams should include a sample and a count of the updates folded
into it. `Debug` and `Trace` add finer per-event detail for players who opt into test logging; they still
must avoid needless work and unbounded file writes on healthy hot paths. Keep a meaningful warning or
error visible at its real severity even when it repeats; a stream of failed invariants needs attention,
not silence. `None` silences the CUO sinks entirely. The keys and their ranges are in
[Configuration keys](configuration.md).

Domain timing in `[Diagnostics]` is optional and disabled by default.
`LatencyInstrumentation` collects per-domain update-pump timing, `LatencyLogIntervalSeconds` sets how
often the aggregate line is written and `SlowFrameThresholdMs` decides what counts as a slow frame.

## Record a stall

Automatic recording is on by default. Open **Online → Preferences → Performance recording**
to change the thresholds, disable automatic recording or record an action manually.
Settings apply locally at any log level, in the menu and during play.

- **Freeze.** By default, two seconds without an update start a recording. The first
  frame and world generation get ten seconds. The next update ends a freeze recording.
- **Sustained slowdown.** Three consecutive intervals of about one second each must
  show a rate below 24 FPS or a drop of at least 50% from normal. For example, a drop
  from 120 to 42 FPS qualifies even though 42 is above 24. A brief dip does not.
  The first test works even before CUO has learned a baseline.
- **Recovery.** Two healthy intervals end a slowdown recording. If updates stay slow,
  CUO saves after 30 seconds and waits for recovery before recording another slowdown.
  A freeze during recording keeps the sampler running until updates return or you stop it.

CUO estimates FPS from game updates in the foreground. It learns the median of the last
15 healthy intervals once it has five. It starts fresh after a focus, menu, world or frame
limit change and skips loading. An active game cap lowers the absolute threshold to at
most 80% of the cap. Set either FPS test to zero to disable that test alone.

A manual recording continues until you stop it or exit.
Use **Stop & save** below Online or return to Preferences. The CUO console keeps the trigger,
sample count, average and peak stack capture time, and the file name. Sampling and writing
can reduce frame rate. Capture time alone cannot predict a frame rate change.

The watchdog retains about five seconds of resource readings and starts sampling managed
stacks when recording begins. Stopping saves just this segment. To stop monitoring, switch
off **Record stalls automatically**. During a recording, after at least
1.5 seconds without updates an icon in the Windows notification area lets you end just
this recording, even if the game UI cannot respond. Windows can hide the banner or icon.

Attach the relevant `.pftrace` from `BepInEx/logs/profiles` if you want to share it. Each
sample is flushed as it is written. After a forced exit open the file as it stands.
An incomplete final packet may be lost. Nothing is uploaded automatically. Review the
file before sharing it as method and assembly names can identify installed mods.

Open the file in Perfetto and select a range on the Main thread's stack samples to see
the callstack flamegraph. Stacks include waits. Compare **Update rate** with **Typical update rate**
when a baseline is available. These counters measure game updates. Compare main-thread CPU with process CPU
(100% per core), working set, private bytes, managed heap size and GC counts. A broad
stack with low CPU can indicate blocking. Native stacks, GPU work and individual objects
are outside the recording. Suspending the entire process or Mono can also stop the sampler.

## Share network measurements

From a checkout with PowerShell 7, run this on each computer after the session.
Use the log from that computer and replace the two paths. For the host use
`-Role Host` and a different output name.

```powershell
./tools/export-cadence.ps1 -Path ./latest.log -Role Guest -OutputPath ./guest.json
```

A rotated `.log.gz` works directly. Choose a new output file each time.
To select part of a session, use `-From` and `-Until` with local log times
such as `2026-12-20T15:30:00`. Selection includes the start and excludes
the end. A traffic line describes the preceding window, normally about
ten seconds. Filtering uses the line's timestamp and keeps the whole window.

The tool reads the log locally. The JSON uses relative times and numbers
peers within each file. It omits names, addresses, chat and original lines.
Review the output before sharing it. Include the build, each player's role,
what they were doing and when they noticed the delay. Match the same action
across views. The first sample on each computer can occur at a different time.

- `windows` contains attempted sends, failures, receives and peer totals.
  `messages` covers fluid regions and limb events. `payloads` covers player
  state and the sender's fluid breakdown. These views overlap. Each list
  draws from the ten largest entries in its own log section. A missing entry
  has unknown volume. Size percentiles are in bytes.
- `health` records round trips, jitter and lost probes. It cannot assign a
  delay to one direction. Optional `pump` entries measure CUO update work.
  The summary cannot recover the spacing of individual packets or displayed
  frames.

## What to search for

| Symptom | Channel | Search |
|---|---|---|
| The plugin never loaded | `LogOutput.log` | the plugin GUID line, and the chainloader's own error |
| A Unity-side crash | `latest.log` | `[ERR]` lines carrying `[Unity:Exception]` |
| A mod did not load, or loaded at the wrong version | `latest.log` | `[Mods] discovered` and the handshake verdict line |
| A specific mod's behaviour | `latest.log` | `[Mod:` plus the mod id |
| Frame pacing under load | `latest.log` | the `[Diagnostics]` latency summary lines |
| A world would not restore | `latest.log` | the archive and lease warnings written while the world opens |
| A previous session for comparison | `BepInEx/logs/*.log.gz` | decompress the dated archive next to `latest.log` |

## Triage order

1. **`LogOutput.log`** — did the plugin load, and did the composition root fail before the CUO log
   existed? A start-up exception also gets appended to `latest.log` directly so the CUO log is not
   empty in that case.
2. **`latest.log`** — read the first `[ERR]` (not the last): the later lines are usually its
   consequences. Warnings name what CUO skipped and why it kept running.
3. **The dated archives** — a symptom that appeared after an update is fastest to localise by comparing
   the previous session's file with the current one.

Green tests and a clean log are development evidence: they prove the logic and the path that ran, never
that a two-client session looks right on screen. That check belongs to the agent's acceptance run
([Agent acceptance workflow](../../acceptance/workflow.md)); only what stays subjective comes back to a
person.

## Related reading

- [Configuration keys](configuration.md) — the `[Logging]` and `[Diagnostics]` settings behind these files
- [Build, test and deploy the plugin](../contributing/build-and-test.md) — the commands, the tiers and the deployment check
- [The life of a mod](../internals/mod-loading-lifecycle.md) — the lifecycle the discovery lines record
- [Review and delivery](../contributing/review-and-delivery.md) — what evidence a change carries before delivery
- [Glossary](glossary.md) — hot reload, evidence, gate

---

[Documentation](../README.md) > [Reference](README.md) > Logs
