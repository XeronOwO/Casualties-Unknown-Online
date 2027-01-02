# Repository map and pitfalls

[Documentation](../README.md) > [Contributing](README.md) > Repository map and pitfalls

---

**After this page** you can say which project a new file belongs to, what it may reference, and which
traps this repository is known for. Read [Build, test and deploy](build-and-test.md) first if you have
not built the solution yet.

## The projects

```text
src/CasualtiesUnknownOnline.Abstractions/      # public CUO API for mod logic
src/CasualtiesUnknownOnline.GameState/         # the deterministic kernel; references no other project
src/CasualtiesUnknownOnline.Protocol/          # wire DTOs and codecs only; no kernel/runtime reference
src/CasualtiesUnknownOnline.Application/       # admission seam + kernel replication
src/CasualtiesUnknownOnline.Runtime/           # DI, logging, BepInEx, Steam, session; never game assemblies
src/CasualtiesUnknownOnline.GameAdapter/       # framework binding to game assemblies and HarmonyX
src/CasualtiesUnknownOnline.BulkTransfer.Core/ # file transfer without engine dependencies
src/CasualtiesUnknownOnline.Plugin/            # BepInEx 5 entry point; thin lifecycle driver
src/CasualtiesUnknownOnline.ModExample/        # the sample mod; references Abstractions only
src/MusicShare/                               # native MP3 selector and positional audio
src/MusicShare.Core/                          # Opus streaming, buffering and host timing without Unity
src/PinyinSearch/                             # native recipe search
src/PinyinSearch.Core/                        # reading table, search settings and console completion
src/RecursiveCrafting/                        # recipe panel and native crafting actions
src/RecursiveCrafting.Core/                   # recipe planning without the game
src/CasualtiesCraft/                          # additional items, recipes and medical equipment
src/SkinSync/                                 # skin previews and in-memory sharing
tools/CasualtiesUnknownOnline.ContractTool/    # contract-row generator; metadata-only, references no src/ project
CasualtiesUnknownOnline.slnx                   # solution
references/                                    # game assemblies, gitignored, populated on demand
reversing/                                     # reverse-engineering workspace, gitignored, never edited
artifacts/                                     # gate and tool output, gitignored
```

The five bundled mods use their own names for project folders and assemblies. A
`.Core` suffix identifies the part that can run without the game. BepInEx uses
the plugin GUID for settings and CUO uses the declared mod ID for activation.
Neither comes from the DLL filename.

## The dependency direction is declared and enforced

`GameState`, `Protocol` and `Abstractions` are the bottom and reference no other project.
`Application` is the only path up from the kernel and may reference `GameState` and `Protocol` only;
`Runtime` reaches the kernel through `Application` (Runtime → Application → GameState) and declares no
direct `GameState` reference, so a session-level decision such as command eligibility has one owner
instead of one per entry point. `GameAdapter` and `Plugin` sit above `Runtime` and never reach
`GameState` directly. Tests and tools are consumers and are not constrained:
`tools/CasualtiesUnknownOnline.ContractTool` reads a game build as metadata and produces the contract
rows a gate compares against the adapter's own declaration, and no `src/` project references it or is
referenced by it.

The declared table is `ProjectDirectionPolicy.AllowedReferences` and the consumer list is
`ProjectDirectionPolicy.ConsumerProjects`, both in
`tests/CasualtiesUnknownOnline.NormativeGates.Tests/ProjectDirectionPolicy.cs`. Adding a reference —
or a project — means declaring it there in the same change; `ProjectDirectionGateTests` fails
otherwise, and its synthetic cases pin that an upward reference, a Runtime that skips the layer, an
undeclared project and a consumer reaching down are all refused.

Only the declared game-facing projects in a satellite mod may reference the game assemblies.
`MusicShare` binds the MP3 item and its Play button. Each device has a Unity source. `MusicShare.Core` uses
Concentus for Opus and resampling, sends pages over the mod packet API and schedules playback
against the host clock. Its tests simulate jitter, disconnection and recovery without Unity.

## Where a new system belongs

[The modification policy](../reference/modification-policy.md) says how a mod may bind CUO; this section
says where a **feature** belongs — the question a contributor actually asks, "should this be its own
mod?". Four layers, in order of distance from the framework:

| Layer | What it is | Ships with the plug-in? | Examples |
|---|---|---|---|
| Framework core | A capability the framework's own operation needs: its control plane, its administration and safety surface, its own results reaching the player, the shared simulation | Yes | the command console, the save layer, the session/world/entity domains, the mod loader |
| Satellite mod | A feature with its own entry point that the framework can run without | Depends on the package | `PinyinSearch`, `MusicShare` |
| Repository tool | Needs neither the game at runtime nor the plug-in's dependency graph; it serves development and verification | No — and it is not a mod | the contract toolchain (`tools/CasualtiesUnknownOnline.ContractTool`) |
| Reusable component | Machinery several consumers can share, with no session vocabulary of its own | Depends on its consumers | the console's input/completion engine; the pinyin matcher core |

**The test** — six questions, in order; the first two decide on their own:

1. Does it own the rules for sessions, authority, world state, saves or mod loading? Yes → framework core.
2. Does the framework still work without it — its administration, its safety surface, its own results
   reaching the player? No → framework core.
3. Can it run without CUO? If so, keep standalone support in the mod. A mod can also depend on CUO services.
4. Is it game-facing experience or session-facing capability? Session-facing → framework core.
5. Would extracting it create a two-way dependency, or force the framework to publish a large new
   contract? Yes → framework core, or a component rather than a satellite.
6. Does it need the game's own code? Yes → the satellite binds it through the declared tier.

Worked examples, so the next reader does not re-derive this:

- **Pinyin search** extends the native recipe search without CUO and adds console matching when CUO is present.
- **Music Share** uses CUO's packet service to play personal tracks for nearby listeners. The session still
  works with the mod disabled, so the player and its streaming code live in the mod.
- **The command console** exposes session administration and save results. It belongs to the framework.
  Its input and completion code could become a reusable component when a
  [second consumer](../reference/modification-policy.md) needs it.

A split is never free: each shipped artifact adds its own build, deploy, verification and acceptance
surface, and a framework whose control plane is an optional add-on has made governance optional.

## Where a document goes

- `docs/en/` and `docs/zh/` — the paired human documentation, path for path identical
  ([Writing documentation](documentation-standard.md)).
- `docs/standard/` — the terminology and pair-alignment registries the rules depend on.
- `docs/contracts/` — the machine baselines and tables the gates and tools read
  ([`abstractions-api-baseline.txt`, the feature matrices and the event-replay matrix](../../contracts/README.md));
  the JSON baselines under `docs/evidence/` still sit beside their subject.
- `docs/architecture/` — the architecture specifications in English: the active design
  ([`current.md`](../../architecture/current.md), [`domains.md`](../../architecture/domains.md),
  [`protocol.md`](../../architecture/protocol.md), `guards.md`, `projection-framework.md`,
  `mod-status-domain.md`, `save-archive-format.md`, `glossary.md`) and the completed evolution history
  under [`evolution/`](../../architecture/README.md). Contributor material, outside the human
  navigation.
- `docs/development/` — the agent-facing reference pages: the repository layout and pitfalls, the
  review prompt, and the game-update runbook.
- `docs/backlog/`, `docs/evidence/`, `docs/decisions/` and the other process records — English only,
  outside the human navigation; their conclusions belong in the pages above.

## Known pitfalls

- A number in a committed document (a count, a line count, a suite total) must be reproducible from
  the tree it describes or carry its source; a figure measured from an uncommitted intermediate state
  is not a fact about the repository.
- Steam P2P is not plain LAN UDP; never mix the two modes.
- Synchronizing Transforms fails on physics, parenting, animation, navigation, rigidbodies and scene
  loads — synchronize game-semantic state instead.
- Hardcoded offsets and private fields break on every game update; scan for the feature instead.
- Harmony patch state leakage: a Prefix that clears an instance field must have its Postfix restore
  it, and a report is sent only after a verified write.
- A Steam receive batch is all-or-nothing: catch per message and release in `finally`.
- Lobby identity must follow the actual lobby, not process history; late Steam initialisation must
  refresh the downstream snapshots that captured a `SteamId` of 0.
- Undefined failure modes are not acceptable: define disconnect, dropout and version-mismatch
  behaviour instead of leaving them to chance.
- `System.Memory` hijacks `Reverse()` on arrays; use a reverse-index loop or `Enumerable.Reverse`.
- Moving a type between projects or namespaces needs the import at every consumer: a file inside the
  old namespace resolved the type by simple name and so carries no `using` for the new one. When the
  move surfaces as `CS0246`/`CS0738` for the moved types while same-assembly types still resolve, the
  cause is that missing `using` — not stale artifacts, the compiler server or type visibility.
- Both explicit and primary constructors are supported. Preserve existing braces and multiline
  bodies during formatting and add missing control-flow braces. After editing the style rules,
  run `pwsh -NoProfile -File tools/test-format.ps1` to check the formatter in a scratch project.
  If a consumer sees an old DLL, check the referenced project's build result first.
- `CasualtiesUnknownOnline.Application` is a namespace, and a namespace member beats a `using` alias,
  so inside any `CasualtiesUnknownOnline.*` namespace a bare `Application` binds to it instead of
  `UnityEngine.Application` — surfacing as `CS0234: … does not contain 'persistentDataPath'`. Alias
  the Unity type (`using UnityApplication = UnityEngine.Application;`) at those call sites.
- A `netstandard2.1` project using `init` or positional records needs its own internal
  `System.Runtime.CompilerServices.IsExternalInit` shim to avoid `CS0518`. Standalone .NET 10
  projects already have the type and do not need the shim.
- The .NET 10 test host can reflect the Game Adapter and read managed fields. It cannot run Unity's
  native `Component.transform`, `GetComponent`, `Physics2D` or `AddComponent` operations. Keep these
  in the adapter and verify their effects in the game.

## How you know it worked

- A new project or reference appears in `ProjectDirectionPolicy` and
  `ProjectDirectionGateTests` is green.
- `RepositoryGateTests.NoAbsolutePaths_NoTrackedMachinePaths` is green, which also covers a new file
  that is not committed yet.
- The file you added is in the project the project-direction table allows, and no game-assembly
  reference appeared outside the Game Adapter.

## Related reading

- [Gates and binding rules](gates-and-rules.md) — the rules behind these gates
- [Build, test and deploy](build-and-test.md) — the commands that run them
- [Writing documentation](documentation-standard.md) — where a page goes instead of a stray file
- [The modification policy](../reference/modification-policy.md) — the stability tiers and what a mod may patch

---

[Documentation](../README.md) > [Contributing](README.md) > Repository map and pitfalls
