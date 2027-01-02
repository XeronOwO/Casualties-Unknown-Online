# Agent reference

The [working agreement](../../AGENTS.md) links to this reference for repository layout and implementation
conventions. Read the relevant section before working in that area.

## Repository Layout

```text
src/CasualtiesUnknownOnline.Abstractions/  # public API; the ONLY package mods may reference
src/CasualtiesUnknownOnline.GameState/     # the deterministic kernel; references no other project
src/CasualtiesUnknownOnline.Protocol/      # wire DTOs and codecs only; no kernel/runtime reference
src/CasualtiesUnknownOnline.Application/   # admission seam + kernel replication; the Runtime's way down to GameState
src/CasualtiesUnknownOnline.Runtime/       # DI/Logging/BepInEx/Steam/session; never game assemblies
src/CasualtiesUnknownOnline.GameAdapter/   # the ONLY framework project referencing game assemblies; HarmonyX
src/CasualtiesUnknownOnline.Plugin/        # BepInEx 5 entry; thin lifecycle driver
src/PinyinSearch/                         # native recipe search
src/PinyinSearch.Core/                    # matcher, settings and console completion
src/RecursiveCrafting/                    # native recipe panel and crafting actions
src/RecursiveCrafting.Core/               # recipe planning without the game
src/MusicShare/                           # native MP3 menu and audio sources
src/MusicShare.Core/                      # streaming, buffering and playback clock
src/CasualtiesCraft/                      # optional items, recipes and medical equipment
src/SkinSync/                             # local skins and in-memory sharing
CasualtiesUnknownOnline.slnx               # solution
references/                                # game assemblies, gitignored, copied on demand
reversing/                                 # reverse-engineering workspace, gitignored
docs/                                      # architecture, decisions, backlog, feature matrices, selfchecks
AGENTS.local.md                            # gitignored local notes; never commit
```

**Targets and dependencies.** Use the .NET 11 SDK. `src/` targets `netstandard2.1` for
BepInEx 5 on the game's Mono, including the in-process acceptance driver. Tests and tools target
`net10.0` (`net10.0-windows` for the acceptance host). The SDK provides .NET Standard references;
NuGet supplies HarmonyX `2.9.0` at compile time and BepInEx supplies it in-game. `Microsoft.Extensions`
stays at `3.1.32` for shared mod contracts. See [local references](../../references/README.md).

**Project direction (declared, gate-enforced).** `GameState`, `Protocol` and `Abstractions` are the
bottom and reference no other project; `Application` is the only path up from the kernel and may
reference `GameState` and `Protocol` only; the `Runtime` reaches the kernel through `Application`
(Runtime -> Application -> GameState) and declares no direct `GameState` reference, so a session-level
decision such as command eligibility has one owner instead of one per entry point;
`GameAdapter`/`Plugin` sit above `Runtime` and never reach `GameState` directly. Tests and tools are
consumers and are not constrained. The declared table is
`ProjectDirectionPolicy.AllowedReferences` and the consumer list is
`ProjectDirectionPolicy.ConsumerProjects` in
`tests/CasualtiesUnknownOnline.NormativeGates.Tests/ProjectDirectionPolicy.cs`; adding a reference —
or a project — means declaring it there in the same change, and `ProjectDirectionGateTests` fails the
build otherwise (its synthetic cases pin that the checker still refuses an upward reference, a
Runtime that skips the layer, an undeclared project and a consumer reaching down).

A satellite mod (policy §1.2) lives in this repository beside the framework and keeps the same
line: only its game-binding half references the game assemblies, and its game-free half is what the
test project references directly.

See `docs/README.md` for the documentation index. Before deciding that a system belongs in the
plug-in or in its own mod, apply the four-layer rule in
`docs/en/contributing/repository-map-and-pitfalls.md` ("Where a new system belongs").


## Architecture & Sync Rules

**Sync model (non-negotiable):**

- `[CRITICAL]` **Local compute, remote verify/sync**: each player simulates its own actions
  with single-player feel; the host never simulates a guest's input-driven behaviour. Host
  authority is limited to global world-state ownership (seed, saves, rulings). The one ruled
  exception (2026-10-18) is the CONTINUOUS VITALS model: the host runs the game's own vital stages
  on its clone of a remote body to compute the three bleeding values the host owns, while every
  event, terminal fact and random outcome stays with that player's client and reaches the host as
  its report/event — `docs/backlog/done/health-simulation-and-host-authority.md`.
- `[CRITICAL]` **Judge where the effect lands (user ruling 2026-09-18)**: a judgment about
  what happens to a player belongs to THAT player's client, on its own view and timeline —
  the victim judges its own hit, the actor and the target judge their own interaction gates
  (line of sight, operation preconditions), and a locally initiated operation (world-time
  acceleration) takes effect locally at once while the host arbitrates and broadcasts the
  shared state. The reach half of that rule is landed and is the seam to copy: the gate is
  evaluated in the `Send*Request` method of the family's Runtime service — the client that
  FORMS the request — and no host handler re-judges a remote actor's reach or distance
  (`docs/evidence/selfchecks/players/interaction-gate-authority-selfcheck.md`). The host owns the world it simulates and the arbitration of conflicting
  claims (first writer wins) — never the verdict on somebody else's body, reach, or timing.
  Co-op work must stay possible: exclusive one-operator locks are the exception, not the rule.
- `[CRITICAL]` **Latency is never a parameter of a judgment**: no judgment, arbitration or
  tolerance may rest on a fixed window that ignores the peer's measured RTT — a locally
  completed action rolled back by a guessed hold (the pickup window) is the smell this rule
  exists to catch. Either the deciding fact is known (a creation judged before any operation
  on it, a tombstone for a refused creation) or the judgment belongs to the client that can
  see it.
- `[CRITICAL]` **A cue that names its target is part of the ruling (user ruling 2026-10-06, decision
  184)**: a cross-player gesture whose target can overlap — two players under one cursor — must NAME the
  player it is about to act on in the cue shown BEFORE the commit, and the rule that resolves the gesture
  always picks the player the cue named. The two halves are one contract: a cue that names one target
  while the resolution picks another is the defect this rule exists to catch, and it binds every
  cross-player gesture whose target can overlap, not only the drag family it was ruled on.
- `[CRITICAL]` **Accept-first sync arbitration — only for state the host can represent**:
  adopt and relay a guest's report first; correct only on an obvious conflict; a correction
  never blocks the player. Strict validation/anti-cheat are low priority until the feature set
  is stable. **Precondition: the host can actually adopt the reported state.** The rule exists
  to stop hard validation and player-blocking corrections, never to accept state the host
  cannot own. A report the host cannot represent — its own content set lacks the
  prefab/template, the id cannot be mapped, the domain object cannot be owned — is REJECTED,
  not accepted: it is neither recorded nor relayed. An accepted-but-unowned record has no owner
  whose death can ever retract it, so it leaks into every later snapshot and resurrects state a
  peer has already destroyed. A rejection must be VISIBLE: answer the reporter so its re-report
  fallback stops, and log/surface the concrete mismatch. Silent drops and unowned accepts are
  both forbidden.
- `[CRITICAL]` **Sync semantics, not Transforms**: synchronize game-semantic state, never raw
  Transform/GameObject state. (Transform sync fails on physics, parenting, animation, nav,
  rigidbodies, and scene loads.)
- `[CRITICAL]` **Dedicated events, not snapshots**: discrete triggers travel as dedicated event
  messages; periodic streams are only fallback/replay.
- `[CRITICAL]` **Deep sync chains**: one operation = one owner; Harmony patches are thin
  adapters; no cross-call business state in patches; reports happen only after a verified
  commit; every operation is recoverable as a complete trace.
- `[CRITICAL]` **Injected state must be authority-safe**: mutable state belongs to its owner;
  DI services are behavior/mechanism, not global mutable state.
- `[CRITICAL]` **No host migration in MVP**: host exit → session ends → guests return to lobby.
- `[CRITICAL]` **Identity, not handles**: use `NetworkEntityId` (epoch + host allocation
  counter + generation), never Unity instance IDs.
- `[CRITICAL]` Network/Steam callbacks never touch Unity objects; main-thread marshaling is
  mandatory.
- `[RULE]` Steam Lobby is discovery/roster only; game data goes through `INetworkTransport` /
  `ISession` / `IPeer` / `INetworkChannel`. Never expose Steam APIs to mods.
- `[RULE]` Host is the only save authority; guests keep local settings only.

**Structure and boundaries:**

- `[RULE]` **The adapter reaches the Runtime through narrow control interfaces** — `ISessionControl`,
  `IWorldControl`, `IItemControl`, `IEntitySyncControl`, `ICharacterDataControl` — never through a
  concrete session service. A capability that starts crossing that boundary gets a port of its own
  rather than an accessor onto the service.
- `[RULE]` **Strict single responsibility**: separate control plane from data plane; a class
  that both holds state and does wire I/O is a smell; split before it grows.
- `[RULE]` **One top-level type per file**; file name matches type name. Nested helper types
  stay inside their container.
- `[RULE]` **Handler pattern**: `[Handler(Key)]` + generic base class + reflection registration
  into DI, with a read-only route table built at startup. No giant `switch`. For large families
  of similar registration code (commands, handlers, providers, packets), prefer discoverable
  attribute + reflection registration over hard-coded linear registration. Keep the explicit
  list when it is genuinely clearer/more auditable; if such refactor space is found during
  development, refactor it or add a backlog item in the same cycle.
- `[RULE]` **Break construction cycles by extracting abstractions**: shrink the dependency
  surface into a standalone object so the dependency graph has no cycle. `Lazy<T>` is a second
  choice; late wiring such as `AttachXxx(other)` is forbidden. Reason about resolution chains
  with "who constructs whom".
- `[RULE]` **State belongs to its owner**: mutable state is held inside the owning object and
  exposed through narrow interfaces; DI services are not a global mutable-state repository.
- `[RULE]` Prefer switch expressions for new code where they read clearly. Keep existing switch blocks during formatting.
- `[RULE]` Prefer HarmonyX; Mono.Cecil only for assembly structure changes. Feature-scan game
  APIs instead of hardcoding offsets/private fields (hardcoded offsets/private fields break on
  every game update).
- `[RULE]` Safe degradation at startup: `Compatible` / `CompatibleWithWarnings` / `Unsupported`
  / `CriticalFailure`; never let a failed patch silently run.

**Architecture gates:**

- `[CRITICAL]` **Architecture over feature/patch stacking**: when a sound architecture change
  can fully satisfy the requirement and remove the root cause, use it. Do not satisfy a need by
  piling on feature switches, narrow patches, per-case workarounds, or local hacks. A patch is
  acceptable only when it is the clearer/less-costly choice and the architecture alternative is
  explicitly documented as not justified in the same cycle. When a better, cleaner architecture
  exists, proactively overhaul instead of continuing to patch an inferior structure — local
  patches on a fundamentally wrong design either fail to fix the problem or create new ones.
- `[CRITICAL]` **Gate escapes must be real responsibility splits**: never delete
  comments/blank lines, shrink formatting, or move code between files just to pass a
  line-count or architecture gate. Extract a single-responsibility type, preserve behavior, and
  keep tests/gates green.
- `[CRITICAL]` **Hard thresholds are enforced at build time**, not by self-discipline: a
  top-level type exceeding 600 aggregate lines (**summed per logical type across its partial files**),
  more than 5 boolean state fields in one type, or multiple top-level types in one file must be resolved
  before the change, not after.
  Enforced by `SourceShapeGateTests.Architecture_OneTopLevelTypePerFileAndAggregateLimits`
  (C# port of the former `tools/check-architecture.ps1`, which no longer exists); over-limit
  exceptions are recorded in `docs/architecture-debt.json`; an exception that is not recorded there, or
  growth past a recorded one, is a hard failure rather than a discussion. Run the three structure questions
  before every change: which domain does this belong to? who owns the state? will the target
  type exceed a limit?
- `[RULE]` **Architecture-first, ask before risky work**: for risky or architecture-affecting
  changes, propose a complete plan (current responsibilities, target domain model, dependency
  direction) and get consent before acting; split by domain in one pass. Test-only hardening
  and behavior-preserving extraction may proceed without prior approval. **When the existing
  mechanism has a structural problem or a clearly better architecture direction appears, the
  current backlog ticket is not the task boundary**: stop the small patching, present the full
  architecture proposal with impact and trade-offs, get confirmation, then implement it in
  stages through the full workflow. "Fix this ticket first", "no time", and "too risky" are not
  reasons to keep patching.


## Known Pitfalls

`[REF]` The traps this repository is known for. Keep these in mind:

- A number in a committed document (a count, a line count, a suite total) must be reproducible
  from the tree it describes, or carry its source; a figure measured from an uncommitted
  intermediate state is not a fact about the repository.
- Steam P2P is not plain LAN UDP; don't mix the two modes.
- Syncing Transforms fails on physics, parenting, animation, nav, rigidbodies, scene loads.
- Over-reliance on hardcoded offsets/private fields breaks on every game update.
- Harmony patch state leakage: a Prefix that clears an instance field must have its Postfix
  restore it.
- A Steam receive batch is all-or-nothing: catch per message and release in `finally`.
- Lobby identity must follow the actual lobby, not process history.
- Late Steam init must refresh downstream snapshots (SteamId captured as 0).
- Undefined failure modes are not acceptable: define disconnect/dropout/version-mismatch
  behavior.
- `System.Memory` hijacks `.Reverse()` on arrays; use reverse-index loops or
  `Enumerable.Reverse`.
- Moving a type between projects/namespaces needs the import at every consumer: a file inside the old
  namespace resolved the type by simple name and so carries no `using` for the new one, and the move
  then surfaces as CS0246/CS0738 for the MOVED types while same-assembly types still resolve. That
  signature means a missing `using`, not a build-system mystery — check the consumers' import lists
  before suspecting stale artifacts, the compiler server, or type visibility.
- Both explicit and primary constructors are supported. Preserve existing braces and multiline
  bodies during formatting and add missing control-flow braces. After editing the style rules,
  run `pwsh -NoProfile -File tools/test-format.ps1` to check the formatter in a scratch project.
  If a consumer sees an old DLL, check the referenced project's build result first.
- `CasualtiesUnknownOnline.Application` is a NAMESPACE, and a namespace member beats any
  `using`-alias, so inside any `CasualtiesUnknownOnline.*` namespace that references the Application
  assembly a bare `Application` binds to it instead of `UnityEngine.Application` — surfacing as
  `CS0234: … does not contain 'persistentDataPath'` (or `version`, `runInBackground`,
  `logMessageReceived`) at the Unity call sites. Alias the Unity type under a non-colliding name
  (`using UnityApplication = UnityEngine.Application;`) and update those call sites; `Plugin.cs` is
  the file that carries it today.
- A `netstandard2.1` project using `init` or positional records needs a project-local internal
  `System.Runtime.CompilerServices.IsExternalInit` shim to avoid `CS0518`. Do not add it to the
  standalone .NET 10 projects.

