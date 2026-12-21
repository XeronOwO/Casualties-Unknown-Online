# Acceptance dependencies

Every capability an acceptance run can use, how the preflight detects it, what it unlocks, and what
happens when it is absent. The machine-specific values behind these checks live in
[AGENTS.local.md](AGENTS.local.md) in this directory (gitignored); this page never carries one.

`dotnet run --project tools/acceptance/host -- preflight` implements the detection column. It is read-only and prints one row
per dependency with a state of `present`, `missing`, `unknown` or `pending` (declared, helper not
built yet — staged work), plus the local facts it could not resolve. Exit code `0` means a full
two-client run is possible, `2` means at least one required capability is not present, `1` means the
preflight itself failed. `hotrepl`, `deploy`, `input` and `sandbox-alt` are reported but never decide
the exit code.

## The table

| Id | Dependency | Capability it unlocks | Detection | Missing ⇒ |
|---|---|---|---|---|
| `steam` | Steam client, installed and startable, with the app id proved to be this install | launching a client that can initialise Steamworks — required even for the host | `steam-exe` resolves and `game-app-id` is cross-checked against the install: the install's own `steam_appid.txt` and the library's `appmanifest_<id>.acf` `installdir` (read for an install under a `steamapps\common` folder) must each confirm it, so every source that exists must agree; a running process is reported but not required, because the run starts the client. A box's freshly started Steam needs a SETTLE before its game client launches: a client started five seconds after the process appeared answered `steamInit=false` and never retried (batch `20261020-a`). A source that contradicts is `missing`, an id no source can confirm is `unknown` — the launch line never runs on an unproven or contradicted id | the game cannot initialise Steamworks, or the launch id names a different app: every row is `blocked`; the fact and the install are made to agree before any launch — the app manifest is Steam's own record of what the launch line resolves, the install's own file what the build declares — and the user is asked when they disagree without an obvious wrong side |
| `game` | the game install with its doorstop and BepInEx | the world itself | `<game-dir>` resolves and holds the game executable, the doorstop DLL and `BepInEx/` | nothing can be observed: every row is `blocked`; ask the user |
| `deploy` | the ticket's build deployed to the selected install | evidence about the right code | the deployed plugin DLL and its `ProductVersion` are checked against this build; the tool checks the selected game process and locked plugin files, not unrelated installs | build and deploy first (workflow §4); resolve a running process or locked DLL for the target install; local Sandboxie shadow-root deployment uses the explicit `-Sandboxed` switch, preserves extra DLLs without validating them, and is not formal acceptance evidence |
| `sandboxie` | Sandboxie's second-client environment | boxed clients | `sandboxie-exe` and the guest root resolve, `SbieDrv` is registered and `SbieSvc` is running | report the service state and skip boxed launches until the service is available |
| `sandbox-alt` | the alternate sandbox and its own evaluator | the third peer's view, so the third-party rows can be judged with three clients in one world | `sandbox-alt-root` resolves, `sandbox-alt-box` and `hotrepl-alt-url` are set, and the alternate client's own sandboxed HotRepl config carries that URL's port, distinct from the host's and the guest's | every third-peer row is `blocked`; the two-client rows still run |
| `hotrepl` | the in-process evaluator in a running client | probes, forced setups, live state reads and assertions | the plugin directory exists under the game's `BepInEx/plugins/`, and the endpoint (`hotrepl-host-url`, `hotrepl-guest-url`) accepts a connection once the client runs | log-based evidence only; rows that need an assertion inside the process are `blocked` |
| `dotnet` | .NET 10 SDK or later and the .NET 10 Windows Desktop runtime | building the commit, running the gates and the `net10.0-windows` host | `dotnet --version` succeeds; this checks SDK availability, not runtime compatibility | no deployable artifact or runnable host: every row is `blocked` |
| `capture` | window-level capture of a running client (the desktop is never required to be clear) | `visual` rows — frames the agent reads | the .NET drawing stack is available and the session is interactive (not a locked or disconnected desktop); the capture targets the client's own window, never the desktop | every `visual` row is `blocked`; `machine` rows still run |
| `input` | in-process probe driving — the evaluator invoked from inside the client; the user's boundary is "the agent may drive the game from inside its process, but must never take over the physical mouse and keyboard", and a message queued on the client's OWN window is inside it: the OS input queue is never touched and no window is activated (decision 237) | reproducing a scenario without a person at the keyboard: entering the world, creating or joining a lobby, starting a run, opening a panel — all through the game's own entry points — plus the gameplay states the UI vocabulary cannot reach through the committed scenario recipes (a carry relation, a forced body state, a movement window, a key the game's own gesture reads; one declared-arg eval per invocation, plus the eval declaration a recipe names, loaded once per client) | `tools/acceptance/driver/InProcessDriver.cs`, the `tools/acceptance/recipes/` directory and the `tools/acceptance/driver/eval-declarations/` directory they name declarations in all resolve (the check is existence); the suite's `drive` verb names the closed vocabulary (`--list-actions`), loads a named declaration (`--action declare --declare <name>`) and runs a recipe (`--action recipe --recipe <name>`), and it drives the evaluator channel the `hotrepl` row reports | a driven setup is not reproducible: rows whose scenario needs one are `blocked`, and replacing them with OS input is neither available nor permitted — never do it |
| `logs` | the three log channels (BepInEx loader log, BepInEx runtime log, CUO's own log) | `machine` rows' evidence | the BepInEx log root resolves under the game install, and under the sandbox guest root when that fact is set; the per-run files appear once a client starts | `machine` rows that depend on a log line are `blocked` |
| `artifacts` | a writable local directory for frames, recordings and probe dumps | keeping heavy evidence out of git | `acceptance-artifacts-dir` resolves; the run creates it when it is missing, and writability is proven by the first artifact written — the preflight stays read-only | run without capture artifacts: `visual` and `feel` rows are `blocked` |

**Launch without elevation requests.** A boxed client needs a running `SbieSvc`. The launcher reports a stopped or unreadable service
instead of requesting elevation. Run acceptance without `RunAsAdmin` or `RunAsHighest` in `__COMPAT_LAYER`: an inherited compatibility
layer can make a sandboxed game request elevation even when its own executable does not. The launcher refuses that environment before
starting any client.

**The example mod is not a dependency, and it is not deployed.** `tools/deploy.ps1` deliberately ships no
`CasualtiesUnknownOnline.ModExample.dll`, so a copy under `<game-dir>` is a leftover of a previous batch
that nothing refreshes: every client loads it at startup, and a stale one breaks the session silently
(batch `20261011-a` lost a cycle to exactly that). A normal run therefore keeps the install free of it. A
batch whose rows judge mod content places the DLL from THIS tree's build output as its own setup step,
names that placement in its scope, and removes it when the run closes. A mod DLL is loaded by BepInEx only
when the assembly carries a `BaseUnityPlugin` type, so the example mod ships an empty plugin shell beside its
`[CuoMod]` class — a batch that places its own fixture mod needs the same shell, or CUO's discovery never
sees the assembly (batch `20261018-u`'s `/idread` answered `Unknown command` until the shell was added).

**A gesture that needs the physical pointer and the key is not a dependency row.** The boundary above is
the rule, and a batch that needs such a gesture has exactly two ways to get one: the user's own hand at the
machine, or a user authorisation for THAT BATCH to drive the pointer and the key itself. Batch `20261011-f`
took the second once — the authorisation is stated in its scope and its record, its actuator lives in the
batch artifact directory, and nothing under `tools/` gained a cursor or keyboard call; the rule is
unchanged, so the next batch asks again rather than inheriting it. A run on either path reads the client's
the acceptance channel stages keyboard state inside the client's own input patch, so a key row does not
need the client in front. Pointer rows still read the client's own `focused` and `inside` state before a
press; a pointer outside the client window makes the frame's raycast cast nothing at all.

Two further report rows are inputs rather than capabilities: `facts` (the local facts file itself) and
`fact` (one row per required key that `FACT-MISSING` names). Both are `missing` only when the facts file
or a key is absent, and both are answered by asking the user for the value.

## The local-facts contract

The preflight resolves its machine values from [AGENTS.local.md](AGENTS.local.md), the section whose
heading names the acceptance environment, as `- <key>: <value>` lines. A key that is absent is reported as
`FACT-MISSING` and is a question for the user, not something to guess. Everything after the colon IS
the value, taken literally: a note appended to it makes the value wrong, and the launch line that
consumes the id directly would break the same way. Put a note on a line of its own, outside the
`- <key>:` pattern.

| Key | Required | Used by |
|---|---|---|
| `game-dir` | yes | `game`, `deploy`, `logs`, the deploy and verify scripts |
| `game-app-id` | yes | launching the host client through Steam |
| `steam-exe` | yes | `steam` |
| `sandboxie-exe` | yes | `sandboxie` |
| `sandbox-guest-root` | yes | `sandboxie`, the guest's deploy-freshness check and logs |
| `sandbox-alt-root` | no | `sandbox-alt`; the alternate client's sandboxed game tree and its own HotRepl config |
| `sandbox-alt-box` | when third-party rows are judged | `sandbox-alt`; the alternate client's Sandboxie box, for its launch line |
| `hotrepl-host-url` | when probes are used | `hotrepl` |
| `hotrepl-guest-url` | when probes are used | `hotrepl` |
| `hotrepl-alt-url` | when third-party rows are judged | `sandbox-alt`, `hotrepl`; the alternate client's evaluator endpoint |
| `acceptance-artifacts-dir` | yes | `artifacts` |

`AGENTS.local.md` is gitignored; it is the only place a machine path may appear. See the shadow rule
recorded there before a sandboxed client starts: a sandbox copy older than the physical install runs
old code, and a stale shadow is removed file by file, never recursively.
## Absent, unknown, unusable

- **Absent** — the preflight proves the dependency is not there. The agent asks the user, records the
  blocker on the ticket, and marks the dependent rows `blocked`. This is the case the workflow is
  built around: a missing Steam, game, Sandboxie or HotRepl must surface as a question, never as a
  silently weaker run.
- **Unknown** — the check cannot decide from outside the client (for example: Steam is installed and
  running, but the account is logged out; the evaluator's port is free because no client is up yet).
  `unknown` is not `present`: the run's first attempt is what settles it, and a failure there is
  reported with the same question path.
- **Pending** — the capability is declared and its helper is still being built. It is reported, never
  counted as missing, and the workflow says which evidence stands in for it meanwhile; no capability
  reads `pending` today.
- **Stale** — the dependency is present but the artifact under acceptance is not the one deployed.
  This is not a missing dependency; it is workflow §4 (build, deploy, verify identity) before any row
  is judged.

## Asking the user

One question per run, in plain language, and it names the concrete options:

1. what is missing and which acceptance rows it blocks;
2. why acceptance needs it (one sentence: "without Sandboxie there is no second client, so nothing
   guest-side can be observed");
3. what can be done — install it, point the agent at an existing copy (the user gives the path, the
   agent records it in `AGENTS.local.md` and never in git), or run this ticket without that capability
   and keep the dependent rows `blocked`;
4. what the agent will do next either way: it records the blocker on the ticket, keeps the ticket in
   `review/`, and continues with other work rather than stalling the whole backlog.

Installing software, changing sandbox configuration or touching the user's Steam account is the
user's decision: the agent proposes, it does not perform it unasked.
