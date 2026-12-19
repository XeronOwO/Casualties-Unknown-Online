# Agent acceptance workflow

Run the game, record each verdict, and update the ticket when its acceptance criteria pass.
See [AGENTS.md](AGENTS.md) for the rules and [dependencies.md](dependencies.md) for the preflight.

Read the machine settings from the gitignored [AGENTS.local.md](AGENTS.local.md).

| Key | What it is |
|---|---|
| `game-dir` | the physical machine's game install |
| `steam-exe` / `game-app-id` | how the host client is launched |
| `sandboxie-exe`, `sandbox-guest-root` | the second client's environment |
| `sandbox-alt-root`, `sandbox-alt-box`, `hotrepl-alt-url` | the third client's environment and its probe endpoint (third-party rows) |
| `hotrepl-host-url`, `hotrepl-guest-url` | the two in-process probe endpoints |
| `sandbox-extra-root`, `sandbox-extra-box`, `hotrepl-extra-url`, `ip-direct-second-port` | fourth client and second group's game port |
| `acceptance-artifacts-dir` | where frames, recordings and probe dumps are written (never committed) |

## A repeat-count question is answered by `plays`, never by a `names` diff

The listener instruments (`audio-watch3` and its siblings) record two different things: `names`, which holds each clip ONCE, and `plays`, which counts one per distinct `AudioSource` that played a matching clip — one per playback. A `names` diff therefore answers "has this clip ever been seen", and it is blind to every repeat: on 2026-11-01 a whole defect report was filed on such a diff ("the peer never plays the lockpick pain") while the same client's `plays` counter read 361 for that clip. Read `plays` for any "once", "again" or "how many" question, and treat a `names` diff as evidence of FIRST sighting only.

## 1. Entry and scope

Use a fresh pair for routine live acceptance and release candidates. The core suite
covers supplies, crafting, transfer, medical treatment, block sync and repair,
save/continue, death and late join. Add cases for the
changed areas and record the unrun cases. A failed or blocked core case
keeps release verification open. Select focused cases to diagnose a particular change. Build the startup hook with `tools/build-native.ps1` when the DLL is missing or its source changes. Deploy the test channel with `deploy.ps1 -Acceptance`.

```powershell
dotnet run --project tools/acceptance/host -- run --game-dir "<game-dir>" --out "<run-dir>" --fresh --suite core
```

Use `--suite all` to run every registered case at milestones while a full sweep takes more than eight minutes.

A focused run can supply missing evidence for a ticket in any status. Its remaining rows determine the ticket's status.

Use the ticket's acceptance criteria, reproduction matrix or final acceptance procedure, plus every behavioural claim its
`What landed` section makes. When a ticket states its expectations only in prose, the run writes the
row table first and records it, so the verdict cannot be reverse-engineered from the result.

Keep cases that share a world or save in one group by default. Start two-pair runs from an idle game with a fresh output directory.
For a standalone boxed host, pass `--host-box` and its Sandboxie drive view as `--host-root` to locate host logs and scratch saves.
Use `run --owned` to start fresh clients and close them automatically after the suite. The host and guest take the top two quarters of the primary work area, including when launched separately. A `two-member` case adds the bottom-left window. Reused clients keep their windows. The standalone launcher installs the startup hook before dispatching any game. Each `run-pairs` worker uses two clients and shares its coordinator's hook. Check `launch.log` for each new client's verified first bottom placement, bounds and process ID. A missing marker or incorrect bounds fail startup.

```powershell
dotnet run --project tools/acceptance/host -- run-pairs --game-dir "<game-dir>" --out "<new-dir>" --suite-a starting-supplies,run-end --suite-b block-reconcile,late-join
```

The parallel run dispatches all four clients before waiting for readiness. Borderless windows start behind existing work and tile the primary monitor's work area. Use `--serial` for the same groups at lower load.
For a complete baseline, replace both suite options with `--balance-from <report.json>`. Supply `totalMs` for each eligible case. The runner writes `pair-plan.json` and keeps the unchipped-world cases together. Run the deferred cases after both pairs exit and check that every case has a verdict.
When a managed client stops responding, its group writes the failed case, `notRun`, unresponsive endpoints and both log tails. Before cleanup it gives a separate writer up to eight seconds to capture a thread minidump of each affected owned process. Keep `report/*-interrupted.dmp` and any unfinished `.partial` files local, since thread stacks can contain process data. The other group keeps running. Ctrl+C or an empty `stop` file stops both pairs. Acceptance clients are muted and the desktop display preferences are restored on exit.

The launcher reuses a startup hook path per DLL hash. If Win32 126 blocks a new hook path in the current desktop session, set `CUO_ACCEPTANCE_HOOK_CACHE` for that launch to the folder containing the identical staged DLL from a successful run. Record each case's verdict and measurements in §7's format and link the record from the relevant ticket.

## 2. Dependency preflight — a gate, not a formality

```powershell
dotnet run --project tools/acceptance/host -- preflight
```

The preflight is read-only. It reports, per dependency: present / missing / unknown, plus the local
facts it could not resolve. Its exit code is `0` when a full two-client run is possible, `2` when a
capability is missing and `1` on its own error.

- **Everything present** → continue.
- **Something missing** → the run does not degrade silently. Ask the user in plain language (what is
  missing, why acceptance needs it, the options: install it, point the agent at an existing copy, or
  leave this capability out), record the dependency on the ticket as an external blocker, mark every
  row that depends on it `blocked`, and carry on with the rows that do not. A missing capability is
  never replaced by a weaker check.
- **The install's BepInEx trees are not all the run's.** An install can carry CUO's tree and whatever the
  machine's owner keeps for their own play, and which one is ACTIVE is decided by the folder the game
  loads. Before any build, deploy or launch, the run asks the C# host
  ([`tools/acceptance/host`](../../tools/acceptance/host)): `host env --mode status` reports the machine (each tree
  classified by its own marker DLL, never by a folder name), and `host env --mode ensure-cuo` makes CUO's tree active.
  An active CUO tree needs no change. A tree swap is refused while any game process is running;
  nothing is killed or moved. The marker names, the process name and the parking name are machine facts
  (`AGENTS.local.md`).
- **Leave other sessions alone.** Send `quit` only to this run's client after matching its launch receipt, start time,
  driver port owner and box membership. Boxed and desktop clients can report the same executable path.

## 3. Acceptance plan

For every ticket in the batch, classify each row before running, and write the classification into
that ticket's record:

| Class | Meaning | Evidence it needs |
|---|---|---|
| `machine` | the outcome is a state, a message or a number (a report arrived once, a value converged, a log line appeared) | a log excerpt or a probe result |
| `visual` | the outcome is something on screen (a flash, a pose, a panel, a layout) | a captured frame the agent reads |
| `feel` | the outcome is how something plays (smoothness, lag, absence of teleporting) | a recording, analysed frame by frame; what stays subjective becomes a residual for the user |
| `blocked` | the capability it needs is missing (preflight) | the missing dependency and the question asked |

The plan then groups the batch into shared setups: which client is host, which scenarios are reached
in the same world, which tickets reuse one another's setup, and what has to be true in the world before
a row can be observed (a world entered, an item held, a peer in range). A ticket whose setup cannot
share the session already running gets its own run, and that decision is recorded.

### Before a row is written, the docs answer first

A row that drives a game mechanism starts from what the project already recorded about that
mechanism, not from a guess made while reading its code. Two commands make that a step instead of a
good intention:

```powershell
pwsh -File tools/knowledge.ps1 -Query "bandage pointer"   # before designing the row
pwsh -File tools/knowledge.ps1 -Changed                   # before the commit, after the work
```

`-Query` prints the design, architecture, decision and lesson lines that carry the words, with their
page and line; open the pages it names before opening the code. `-Changed` runs the other way: it
prints, for each file this checkout changed, the pages those words live on, so the pages this change
made false are updated in the same commit. A mechanism page that describes behaviour the row had to
work around (our own overlay reading the pointer first, a panel that must be closed) is itself part of
the row's evidence: quote it in the ticket's record.

## 4. Build, deploy, artifact identity

Acceptance runs against a commit, never against a dirty tree with an unrecorded build.

```powershell
dotnet build CasualtiesUnknownOnline.slnx
powershell -ExecutionPolicy Bypass -File tools/deploy.ps1 -GameDir "<game-dir>"
powershell -ExecutionPolicy Bypass -File tools/verify-deploy.ps1 -GameDir "<game-dir>"
```

Record the installed `ProductVersion` including `+<sha>` from `verify-deploy.ps1`.
For a candidate, extract one Full ZIP at the game root with a clean plugin folder and verify with
`tools/verify-deploy.ps1 -GameDir "<game-dir>" -ReleaseZip "<zip>"`. Add the Release acceptance
channel separately and the example assembly only for `sample-mod`. The launcher copies the ZIP's
extensions in place. Developer installs use `tools/bundled-mods.json` and disable duplicate core
copies. Verify hashes and check other sandbox shadows on each client.

- **One install, one build, both clients.** `-GameDir` names the install the boxed clients mirror
  (`AGENTS.local.md`); each boxed client loads the desktop tree's plug-in copied into its own copy of
  THAT install, so naming a second install (the demo, another copy) makes the host and the member play
  different game data and the join fails. Before the pair starts, print both clients' executables and
  require the same install, and require the deployed plug-in to be this tree's `+<sha>`. A pair that
  fails either check produces no reading.

## 5. The two-client session

Run the setups in order in one session and collect each scenario's evidence while it is live.

- The **host** runs on desktop or in the selected sandbox. Core and full selections drive IP direct.
- To trace generation differences, launch with `CUO_ACCEPTANCE_BLOCK_TRACE=1`. The acceptance plugin
  writes the first `SetBlock` call chain per cell at `y >= 900` to the BepInEx log.
- The launcher seeds a separate CUO configuration per role under `saves.config` beside the suite's
  `saves` directory. A relaunch reuses that role's copy. Command history, profiles, mod state and bans
  stay with the copy. `-cuo-acceptance` suppresses native settings saves and achievement unlocks.
  The desktop watcher restores Unity display, locale and native progress values after the process exits.
- The **guest** runs in the Sandboxie sandbox named by `sandbox-guest-root`, started after the deploy.
- The **third client** uses `sandbox-alt` and `hotrepl-alt-url` to join the same lobby through Online UI.
  Mark third-peer cases `blocked` when this client is unavailable.
- Both connect through the game's own Online UI. A Steam interoperability check is opt-in and needs
  two signed-in Steam accounts that own the game and can join each other's friends-only rooms.
  `-cuo-acceptance` limits Steam rooms to two friends. Confirm the restriction in the host startup log
  before selecting Create in the Online UI. See the [handover check](../backlog/done/1.0-transport-handover-identity.md#opt-in-steam-verification).
  `dotnet run --project tools/acceptance/host -- launch` reuses responding acceptance clients, leaves Steam
  running, syncs the desktop plug-in to each box before launch and waits for every endpoint.
  Run `host-crash-restart` separately without `--owned` so the suite can relaunch the host after its planned exit.
  Every machine value is a parameter; a value left out comes from the gitignored local facts file, and a
  value in neither place is a named error. `--only host|guest|alt` narrows the run; `--restart` replaces
  the named clients instead of reusing them.
- For Steam, open `tab.home` and select `home.transport.steam`. Click `home.create_lobby` on the host.
  On the guest, set `home.lobby_id` and click `home.join`. Wait for an active session on both clients
  and the guest in the host's `handshakenMembers`. The guest role can appear before the handshake.
- Probes and actuation use the in-process evaluator at `hotrepl-host-url` / `hotrepl-guest-url`:
  reading live state, forcing a setup, or asserting that a message was handled. The vocabulary lives in
  the suite's own action client — `CasualtiesUnknownOnline.AcceptanceSuite.exe drive --url <ws> --action …`
  — with `state`, `open-window`, `click`, `set-text`, `close-window`,
  `start-run`, `continue-run`, `leave-world`, `console`, `quit`; it reproduces a setup through the Online
  UI's own registered controls, the game's own run entries and the CUO console, never through OS-level
  keyboard or mouse. Gameplay states that vocabulary cannot reach — a carry relation, a forced body state,
  a movement window, a key a gesture reads — are the committed scenario recipes under
  `tools/acceptance/recipes/`, run one eval per invocation with
  `--action recipe --recipe <name> --arg <key=value>`; each recipe declares the arguments it uses and the
  tickets it serves, and a multi-step scenario is the run's own loop of invocations. A recipe that needs an
  eval declaration says so in its own header (`// requires: <name>`), and the run loads that declaration
  once per client with `--action declare --declare <name>` before the first step that uses it. Declaration
  pitfalls: a nested lambda that captures a local fails with no diagnostic — inline the value; a value a nested
  delegate must read is a literal inside it; a reflected member read that answers its default is a defect in the
  READ (try the property before the field). Ad-hoc
  probes stay evals of the same channel, and a batch-local sender of the `probe.ps1` shape substitutes
  `{{key}}` text VERBATIM: its template spells a string placeholder with its own quotes
  (`var mode = "{{s:mode}}"`) and its `-Arg` takes the full typed name (`s:mode=probe`), where the
  committed driver's `{{s:key}}` inserts the quotes and its `--arg` takes `key=value`; a bare word the
  raw replacement leaves in the code comes back as `(1,1): InteractiveHost` (batch `20261020-a`). A window
  whose two carriers are written at different moments — an item report at once, the member's 1 Hz character
  report up to a second later — is held OPEN by parking the receiving family (`net-drop-message` on the
  host), never raced: one driver call's own gap exceeds the 1 Hz period, so a cut issued "right after" the
  action lands outside the window and reads as agreement (batch `20261022-c`; the stored carrier is
  `tools/acceptance/recipes/saved-character-read.cs`). The socket
  dies with the game process, so a restart means reconnecting before the next probe. A probe's answer
  travels as ONE eval value, so a full table of a dense world does not fit: batch `20261021-f`'s
  `enemy-table-read` and `enemy-scene` on a 956-enemy world both answered `answered with a truncated value;
  the answer is not usable`, and the rows were judged from a batch-local probe that filtered to the ids or
  the radius under test. Read a large table through a probe that filters or aggregates it, and cite the
  compact answer and the probe source in the record.
- **A key message reaches the game only while the client's own window is the foreground window.** A batch
  that plans key rows checks that fact FIRST; when the client the run started is behind another window, the
  run asks the user for a one-time switch of THAT window (the message channel itself never activates a
  window), and records the switch. `posted=true` with `heldAtEnd=false` is the tell that the game did not
  see the key.
- Capture is per row, not per run: one frame (or recording) per `visual` / `feel` row, captured from the
  client's own window (never the desktop, so the run never needs the clients in front), written to `acceptance-artifacts-dir` under an artifact id, plus the log excerpts a `machine` row needs.
  The capture itself is the C# host's [`capture` command](../../tools/acceptance/host/WindowCaptureCommand.cs)
  (`host capture --pid <client> --out <artifacts-dir>\<artifact-id>.png`): it finds the client's own window, renders
  it with `PrintWindow` + `PW_RENDERFULLCONTENT` (no activation, no foreground), and refuses a hidden or zero-size
  window rather than writing an empty frame (verified 2026-10-24 on the 1280x720 window: 1298x767 with the CUO
  overlay legible — the bitmap is the whole window, title bar included, so a box row is judged on the canvas inside
  it).
  **A sandboxed client is capturable once the box stops hiding it**: Sandboxie's `CoverBoxedWindows` (and its
  sibling `BlockScreenCapture`) must be OFF for that box, or the host sees a covered window and
  `Get-Process` reports a zero `MainWindowHandle` (measured 2026-10-24: a guest client ran with its plugin
  loaded and handle 0). Turn them off per box with
  `SbieIni.exe set <box> CoverBoxedWindows n` and `SbieIni.exe set <box> BlockScreenCapture n` (the tool writes
  `Sandboxie.ini` without elevation), then restart the CLIENT — its settings are taken at process start — and
  leave the box's Steam running; a running client keeps the old setting, so only the client is restarted. After
  that the sandboxed window captures like any other (verified the same day: 1298x767 with the CUO overlay
  legible). A visual row whose evidence must be on a GUEST is therefore capturable, not a residual, once the two
  settings are off.
  On a DPI-scaled display the capturing process sets its DPI awareness before `GetWindowRect`/`PrintWindow`;
  otherwise the bitmap is the physical window and the canvas's right/bottom — the launcher, a docked panel —
  are cropped out of the frame. **A frame's pixels are not the canvas's units**: the UI layer a row is about
  may be laid out on its own reference resolution (batch `20261020-a` read a 1920x1080 overlay canvas on a
  1280x720 window), so a box row is judged on the live rect's own canvas coordinates and the frame carries the
  look, never a pixel measurement of the label.
- **The characters are part of the setup, and a restore is read back.** Restore each character BEFORE the
  long row work, and keep checking: an unconscious healer is refused, so a heal attempted after a character
  has already collapsed does nothing. There are three INDEPENDENT heal surfaces: the game's own `heal`
  console command (item-free, on the LOCAL body; CUO extends it with severed limbs and hollow), CUO's own
  console `/heal` cheat command (the immediate full reset of a selected player, cheat-family permission;
  `done/heal-cheat-command-state-reset.md`, accepted by batch `20261018-u`), and the remote-medical UI's
  item-based cross-player treatment. The run restores with whichever is deployed, gives the item for the
  medical path, and reads the vitals back (`body-read`, `wound-read`). A host left in a near-death state is
  a setup defect, not a row's finding: rows judged on its frame are re-read once it is restored.
- **A forced critical state names the body's role.** A VIEWER that must keep a native panel open is forced
  through the septic-shock clause (`septicShock` 90: 0.07/s decay, no fibrillation trigger), because the
  hunger/limb clause (`hunger < 0` and limb-0 `muscleHealth` < 25) drops consciousness within seconds and
  the game closes the WoundView with it; write the game's own public `Body` fields the 1 Hz snapshot
  captures, and restore and read them back like any other forced state.
- **A panel sound row names each AudioSource's own clip.** A panel's native critical loop can be its own
  clip (`WoundView`'s is `healthpanel-alert`, which already reads the displayed body) while the heartbeat
  family is `heartthump*`: read the clip off each AudioSource and call a panel "double sound" only when the
  same native sound is duplicated, not when two different native sounds play.
- **The pointer AND the mouse buttons can be driven in-process (`virtual-input`).** `GameAdapter/Acceptance/VirtualInput.cs` patches
  `UnityEngine.Input.mousePosition` (a MANAGED getter here: `Input.get_mousePosition_Injected(out Vector3)`) and the three button methods, which are
  `extern` + `[MethodImpl(InternalCall)]`. **The buttons ARE patchable**: HarmonyX answered `patched (no IL body — native backend)` for
  `GetMouseButton`, `GetMouseButtonDown` and `GetMouseButtonUp` — it detours the native entry — so "no IL body" is a reason to try the native backend,
  never a verdict (measured 2026-10-27 on the deployed build: `buttonPatches: 3`). The recipe
  `virtual-input mode=install|move|press|release|clear|clear-buttons|uninstall|report` stages a screen position (origin bottom-left) and/or a button, and
  the game's own reads answer the staged state: `press` gives `held=true, down=true, up=false` in that frame, a later call gives
  `held=true, down=false, up=false`, `release` gives `up=true` for its frame only, and `uninstall` puts the real input back. It is OFF by default and
  nothing but that recipe reaches it, so a player's session never sees it. Verification needs ONE client
  (`dotnet run --project tools/acceptance/host -- launch --only host`), because the patches are client-local.
- **A recipe's body is ONE line.** The client evaluates a submission as one top-level expression through a Mono.CSharp REPL, so a body that opens a
  block on one line and closes it on another is refused as `eval 'recipe:<name>' failed: (1,1): InteractiveHost` — the same answer whether the file is
  new or an existing recipe's header with a new body, which is why the failure looked like "new files are rejected" (ticket
  `done/new-recipe-files-are-rejected-by-the-evaluator.md`). Statements are fine inside the block; newlines in the body are not. The older recipes that
  are multi-line predate this and reach the evaluator through a buffering path — write new ones on one line. Two other shapes explain the same symptom and
  are worth ruling out first: a UTF-8 BOM (PowerShell's `[System.IO.File]::WriteAllText` adds one; the evaluator answers `(1,1)` for it) and a body
  whose last token is not the closing `}))()`.
- **`settings-open` takes two calls.** `settings-open tab=-1` builds the settings menu; a single call that also selects a page throws a null
  reference inside the same eval. Build it, then select the page (`tab=3` answers `active=true, parent="Canvas", tab=3`), and the key-bind rows
  are clickable for the capture recipe.
- The run closes cleanly: quit both clients through the game, then stop what the run started.

## 6. Verdicts

Every row ends in exactly one of: `pass`, `fail`, `unproven`, `blocked`, `residual`.

- `pass` requires evidence produced by this run, against the deployed artifact, and the evidence is
  named in the record. Reading the captured frame is part of judging a visual row.
- `fail` names what was observed against what was expected; it is the input to the rejection path.
- `unproven` is honest, not a soft pass: the run could not put the world into the state the row
  needs, or the evidence is ambiguous. An `unproven` row keeps the ticket open.
- `blocked` names the missing dependency.
- `residual` is a row only a person can judge; it goes to the user's list, never to a self-issued
  pass.

A row that needs a running client is **not** a residual: the run starts one. A ticket's own sentence that a
surface is "verified by the user on the physical machine" describes what its writing cycle could not do, not
what this run cannot do; whether the run can reach the row is what the preflight's
`RESULT: OK - a full two-client run is possible` answers, and a run that can start clients must start them.
Only a judgement no run can produce — a taste, a feel, a call only the owner can make — is a residual. A row
the run genuinely cannot produce because a dependency is missing is `blocked`, with the question asked (§2) —
never a residual, and never a pass.

- A row whose expectation is an absence (zero `<warning>`) is read from the run mark through at least one
  full periodic cycle of the mechanism that can emit it; an entry-edge-only read is not evidence. A mark is
  a byte offset into the file it named, so a member's rolling log that rotates under Debug-level volume
  makes the old offset land in unrelated lines: print the window's first and last timestamp and re-mark
  after a rotation before judging an absence (batch `20261021-e`'s guest log).
- An "the event arrived" condition names the MOVED item: a container whose contents moved is watched for
  divergence only and owns no `[CarriedSync] applied` line when its own row did not change. A judgement
  that demands an applied line for the parent fails a clean run — batch `20261025-c`'s driver did, and the
  window's evidence was re-judged against the child's fact.

## The wall-time reading

Record the report's `Wall time`, shared setup and per-case durations.
Compare runs with the same case scope and capabilities. Eight minutes is
the target for running the full suite in a routine iteration. Report
unrun cases in each focused or core run. The
[acceptance duration ticket](../backlog/done/1.0-one-acceptance-run-covers-every-case.md)
tracks the latest recorded timings and unexplained costs.

## 7. The record

One record per ticket — `docs/evidence/acceptance/<ticket-slug>-<yyyymmdd>.md` — committed, English,
no machine values: the local artifact directory is referenced by the key name, the frames by artifact
id. Every record names the batch it belongs to, so a later reader can find the sibling tickets, the
shared build and the session they came from.

```text
# Acceptance record — <ticket title>

- Ticket: <slug> — verdict: moved to done/ | back to todo/ (status field: `- Status: Todo — Rejected (…)`) | stays in review/
- Batch: <run id, e.g. 20260927-a> — tickets <slug>, <slug>, …
- Commit: <sha> · Deployed artifact: CasualtiesUnknownOnline.dll, ProductVersion +<sha>
- Run: <start> → <end> · Host: physical machine · Guest: sandbox
- Dependencies: <ids used, from dependencies.md>
- Artifacts: <artifact-id> (<kind>) in the directory named by acceptance-artifacts-dir

| # | Row | Class | Verdict | Evidence |
|---|---|---|---|---|
| 1 | … | visual | pass | <artifact-id> |

## Residuals for the user
<the rows a person must judge, each with its artifact id, in plain language>

## Limits
<what this run could not prove, and why>
```

## 8. Ticket transition

- Every ticket in the batch whose rows all `pass`, or whose remainder are `residual`, moves to
  `docs/backlog/done/`; the index rows move in the same change and each ticket links its record.
- A ticket with a `fail` or `unproven` row moves back to `docs/backlog/todo/` with
  `- Status: Todo — Rejected (…)` (the field repeats the folder's label) and the failing row named;
  the fix is ordinary development work.
- A ticket with a `blocked` row stays in `review/`, the blocker and the question asked are recorded
  in the ticket, and the acceptance record says so.
- `BacklogIntegrityGateTests` refuses a ticket that is not listed exactly once in its own section, so
  the moves and the index are one edit.

## 9. Residuals to the user

Residuals are batched: one message per run, plain language, each item saying what to look at and
which artifact shows it. The user's answer is recorded back into the records — a rejected residual
returns that ticket to `todo/` with the same rejection marking as a failed row.

## 10. Lessons and the closing harvest

Before the run closes, fold what it taught ([AGENTS.md](AGENTS.md) rule 9): reusable lessons into
[lessons.md](lessons.md), machine values and local gotchas into `AGENTS.local.md`, and anything the run
proved wrong or missing about this page into this page. That ledger holds only what has no other home —
an entry is ONE bounded line naming the carrier its reader opens, a rule a page, a recipe or a tool can
hold goes there instead, and an entry whose conclusion has landed elsewhere is deleted rather than
repeated (`AcceptanceLessonsGateTests` refuses the narrative shape). A batch that ends without a lessons
pass is not finished — the next batch pays for whatever this one noticed and did not write down.

An acceptance conversation runs the same pass on its own before it ends, unasked: the agent summarizes
what the run taught — what worked, what it stepped on, and the scripts or snippets it wrote. A helper
general enough to reuse moves into `tools/acceptance/` (or the local artifact area named in the closing
report when it is machine-specific) so the next run starts from it instead of rediscovering it; a script
that stays only in a transcript is lost. The closing report names what was harvested and where it landed.

## Capability status

Which steps of this page are executable today, and which are still being built:

| Step | Status |
|---|---|
| 2 — dependency preflight | **executable**: `dotnet run --project tools/acceptance/host -- preflight` |
| 1, 3, 6, 7, 8 — plan, verdicts, record, transition | **executable** as a procedure; the run is driven by the agent, not yet by a script |
| 4 — build, deploy, identity, shadow rule | **executable**: existing `tools/*.ps1` plus the local shadow rule |
| 5 — session, probes, capture | **partly executable**: a running client is driven through the suite's `drive` command, which acts through the Online UI's own registered controls and runs the committed scenario recipes (`tools/acceptance/recipes/`) for gameplay states the UI cannot reach, one eval per invocation, loading the eval declaration a recipe names (`--action declare`, once per client) before the first step that needs it; launching both clients, frame capture and the log channels keep their steps, and each run records which mechanism produced each piece of evidence |

## Limits

- A run proves what it observed; it cannot prove the absence of a rare race by playing once. A row
  about timing or frequency gets several repetitions and says how many it ran.
- Frames are read, not measured: a judgement call that depends on millisecond feel stays a residual.
- The dependency table is the boundary of what a run can do. Anything outside it is not "untested" —
  it is `blocked`, with the question asked.
- **A host rule cannot be changed from inside a run.** The admin page's rule rows are native
  `TMP_Dropdown`s whose options carry no CUO control ids (an invoked row highlights the field, and the
  driver has no value-carrying selection), and no console verb writes them; a row that needs a non-default
  rule is `unproven` with the gap recorded, never approximated by editing the config under a live session
  (batch `20261023-f`'s row 7).

## The drag batch (the input sequence, written down before it runs)

The remaining rows of the drag family (`cross-player-drag-use-feedback`,
`cross-player-drag-use-model-bounds`, `topical-limb-action-shape`, `remote-medical-treatment-operations`)
all need the same gesture, so they are ONE batch with one launch and four verdicts:

1. **Launch both clients once** (`dotnet run --project tools/acceptance/host -- launch`), form the session, enter the world. **Then close
   the Online UI window on the client that performs the gesture** (`-Action click -ControlId window.close`): CUO's own
   `PlayerCameraHandleInputPatch` skips the native `HandleInput` while that modal is open, by design, so a key sent before
   the window is closed never reaches the game — the socket keeps answering, so the batch reads its evidence with the modal
   down and the gesture is the only thing the game sees.
2. **Point at the target**: `drive --action recipe --recipe screen-project --arg x=… --arg y=…`
   on the dragging client answers the target body's CLIENT pixel and the panel's own screen rect. The
   recipe exists because the projection has to come from the game's own camera; a guessed pixel is not a
   gesture.
3. **Find the item's slot** with the inventory probe (the item's held position on the client), because a
   drag starts on the item, not on a control id.
4. **Perform the gesture** with `CasualtiesUnknownOnline.AcceptanceHost input --action drag --pid <dragging client>
   --from-x … --from-y … --to-x … --to-y …`: press on the item, move to the target body's pixel, release. Every
   point is CLIENT coordinates. This is the one OS-level door, authorised per batch; it may bring the window forward
   because the row needs the game's own focus path — a capture never does.
5. **Read the verdict from the clients' own logs**, never from the picture: the cue line and the refusal
   line are on the operator's side, the applied/inventory result on the target's side.

**Two staging facts this project's own mechanisms impose.** A guest's cheat verbs are gated by the host's roster — a
guest's `/heal` is refused with "the host's cheat roster … does not name you, so /heal cannot land. The host grants it
with /op" until the HOST has run `/op <that member's steam id>` (the roster is announced to every member, and the
member's own state then responds even though the first local answer may still carry the old refusal). And a release
that should be a **use on another player** must happen with the remote backpack CLOSED: the open backpack is itself the
display target, so a release over it lands in the backpack instead of running the use the row is about.

**Keep the staged character healthy, and do not park it for long.** The user's ruling (2026-10-25): a body left
injured or idle across a long batch accumulates the game's own negative effects — wounds, pain, a collapsing mood —
and ends up in states that corrupt the next scenario (a zeroed happiness starts the unexitable self-harm episode
described below). So a run's phases are short, no phase leaves the character wounded on purpose beyond the row that
needs it, and staging that hurts the body is undone as soon as its reading is taken rather than at the end of the
batch. The recovery, in order, is `/heal @s` → the `body-mood` recipe (`value=70`) → the `selfharm-finish` recipe,
confirmed by `health-read source=local,target=none` (non-zero `happiness`) and `minigame-end` (`none`).

**Between phases of a long batch, restore the played character.** Staging vitals, inflicting damage and
running operations leaves the body in whatever state the scenarios produced — and `/heal` restores health,
vitals and consciousness but does **not** move mood, so a character can end a batch with every value healthy and
`happiness: 0`, which the game presents as depression. Two consequences follow, and both were produced by this
project's own batches: a zeroed happiness **starts a native `SelfHarmMinigame`**, whose `CanExit()` returns
false by design, so the pause key cannot leave it and the only exit is to make the remaining cuts the way the
player does; and while any minigame runs, the game's own drag bracket refuses to start
(`HandleDragging` requires `!MinigameBase.main.currentMinigame`). The recovery order is therefore
`/heal @s` → the `body-mood` recipe (`value=70`) → the `selfharm-finish` recipe, and the confirmation is
`health-read source=local,target=none` showing a non-zero `happiness` with `minigame-end` reporting `none`.

The sequence is recorded here because a gesture is a call site and a claim about it must be falsifiable
before the run: a step this list cannot perform is a design defect, not a batch failure.

## A failed eval poisons its client

A recipe is one expression, not a class: its first line is `// recipe: <name>`, arguments are declared as `// args: k=n` and read through `{{n:k}}`/`{{s:k}}` placeholders, and the whole file is compiled as a single C# expression. A declaration is a class whose first line is `// eval declaration: <file>` and whose second is `// declares: <Type>`. The in-process evaluator compiles at C# 7.3: `is not`, switch expressions and target-typed `new` do not load.

When a declaration load or a recipe compile fails, the evaluator's compilation unit stays poisoned on that client: every later eval there, including `-Action state`, answers with the same stale `(line,col): Type.Member` error. The only recovery is a fresh client process, so a failed instrument costs a restart — write a new instrument against a known-good shape (a copy of a working file), delete the dead cut, and never re-declare a broken one under the same name. Measured 2026-11-06: three bystander restarts in batch `20261106-l`, each one a failed shape rather than a fixture.
