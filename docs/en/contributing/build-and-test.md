# Build, test and deploy the plugin

[Documentation](../README.md) > [Contributing](README.md) > Build, test and deploy the plugin

---

**After this page** you can build the solution, run the smallest test subset that can catch your
change, deploy the plugin into your own game, and open the log that explains a failure. You need a
development checkout ([Set up a development environment](../start/set-up-dev-environment.md)) and a
.NET 11 SDK for the C# syntax in this tree. Tests and tools run on .NET 10, including the
Windows Desktop runtime for the acceptance host.

## The commands

```bash
dotnet build CasualtiesUnknownOnline.slnx      # every project
dotnet test CasualtiesUnknownOnline.slnx       # the gates and the behavioural suite
dotnet format CasualtiesUnknownOnline.slnx     # formatting; mandatory before a commit
```

For command-line builds, the repository's `Directory.Build.rsp` keeps the SDK's default parallelism
but turns off MSBuild node reuse and shared compilation. The workers exit when the build finishes.

`dotnet build` and `dotnet test` must pass before every commit. `dotnet format` is backed by two
build-time mechanisms: `.editorconfig` raises the style rules to error severity, and
`EnforceCodeStyleInBuild` in each project file makes the compiler enforce them, so imperfect style does
not build. Two filters keep the loop short:

- `dotnet test CasualtiesUnknownOnline.slnx --filter "Category!=Integration"` — the fast inner loop.
- `dotnet test CasualtiesUnknownOnline.slnx --filter "FullyQualifiedName~<class>"` — one class or one
  family.

A change that touches `src/`, `tests/` or `tools/` runs the whole ladder. A pure documentation change
— no file in those three directories — skips build, test and format: review the diff and commit it
directly. When a documentation change describes a code change, it is committed together with that
code and the gates run in the same commit.

## What the test command runs

`dotnet test` runs two projects:

- the behavioural suite, `tests/CasualtiesUnknownOnline.Tests`;
- the normative gates, `tests/CasualtiesUnknownOnline.NormativeGates.Tests` — the C# replacement for
  the former `tools/check-*.ps1` scripts, which no longer exist.

Run the gate project on its own while iterating: it finishes in seconds, and its failures name the
rule they enforce, so the message usually already says what to change. Which gate enforces which rule
is the [rule-to-gate map](../../evidence/normative-gates.md); the conventions themselves are
[Gates and binding rules](gates-and-rules.md).

## The contract the suite keeps about itself

Tests here are expected to be runnable in any order and in parallel, so the suite carries its own
rules. They are binding, not preferences:

- The runner configuration is `tests/CasualtiesUnknownOnline.Tests/xunit.runner.json`.
- A class that writes a process-global static field joins the `GameAssembly` collection
  (`tests/CasualtiesUnknownOnline.Tests/Patching/GameAssemblyCollection.cs`), enforced by
  `TestIsolationGateTests`: xUnit v2 runs different collections in parallel, so two such classes would
  race on the same Unity/game-assembly static.
- The test composition must not write a per-node rolling log file
  (`tests/CasualtiesUnknownOnline.Tests/Fakes/TestLogging.cs`).
- No test class may exceed 40 real xUnit cases or data rows, `MemberData` expansion included —
  `TestClassSizeGateTests.NoTestClass_ExceedsTheCaseLimit` enforces it at runtime. Split an oversized
  class by behaviour family; raising the cap needs the same measured evidence a stage change needs.
- Keep classes small enough that no single class dominates the run, and record a runtime change with the
  three-run median method in [test-parallelization.md](../../evidence/test-parallelization.md).
- Behaviour-family splits share stateless helpers and must never duplicate `MemberData` rows: the kind
  shards have to stay a partition, which a guard test asserts. A class may share a read-only query facade
  as an `IClassFixture` (for example `DirectionProbe`, which exposes only pure queries and keeps its nodes
  private), but never a mutable session or world fixture.
- A class that constructs the production composition root, a full simulation world or replay harness,
  a shared full-stack fixture, the game-assembly reflection host (`GameAssemblyHost`) or real loopback
  sockets (`IpDirectTransport`) carries `[Trait("Category", "Integration")]`. Untagged classes are the
  fast inner loop.
- The runner thread cap stays `1x` (the logical processor count). The measured alternatives and the
  rule that summed test time is never compared across thread settings are in
  [test-parallelization.md](../../evidence/test-parallelization.md) §7.5 and §9.

## Target and packages

- All 17 projects under `src/`, including the in-game acceptance driver, target `netstandard2.1`.
  The SDK supplies the reference assemblies. BepInEx 5 loads the plugin on the game's Mono runtime.
- The five standalone projects under `tests/` and `tools/` target `net10.0`, except the Windows
  acceptance host (`net10.0-windows`). None of those outputs belongs in the plugin directory.
- NuGet downloads packages from nuget.org, nuget.bepinex.dev and nuget.samboy.dev.
  The repository's `NuGet.config` uses nuget.org for vulnerability data. Restoring a tool
  that has no BepInEx dependencies can therefore run the audit without contacting either BepInEx feed.
- The session environment tests rebuild the acceptance host and its references in a temporary
  directory so a running acceptance session can keep its binaries open. NuGet checks the normal
  `obj` directory of each project and restores missing or changed dependencies. A new temporary
  output path alone does not force another download of the advisory data.
- `Microsoft.Extensions` stays at `3.1.32` because mods share those assemblies with CUO. Do not ship
  another copy with a mod. `SourceShapeGateTests.GameAndToolTargetsAndSharedModDependencies`
  guards the target split and the shared dependency versions.
- NuGet provides HarmonyX `2.9.0` for compilation. In the game, BepInEx owns `0Harmony.dll`.
  Do not copy that DLL or `netstandard.dll` into the plugin or [local references](../../../references/README.md).
- Game assemblies stay out of git. Within the framework, only the Game Adapter may bind private game types.
- Rebuild existing mods for `netstandard2.1` against the new Abstractions, especially if they pass binary
  `ModValue` data. On Mono, `ReadOnlyMemory<byte>` from `mscorlib` and `System.Memory` are distinct types.
- After changing packages, run `./tools/mono-smoke/Run.ps1 -GameDir "<game-dir>"` after the build.
  It checks the deployment set on the game's Mono in an isolated process without launching the game.
  The loose build also checks discovery, project links and embedded icons for all five bundled mods,
  then resamples, encodes and decodes silence with Concentus. The codec uses the
  `System.Memory` assembly shipped by the plugin for its `Span` arguments. Mixing in Unity's
  `mscorlib` spans here causes a missing-method error that desktop tests cannot reproduce.

## Deploy into your own game

```powershell
powershell -ExecutionPolicy Bypass -File tools/deploy.ps1 -GameDir "<game-dir>"
powershell -ExecutionPolicy Bypass -File tools/verify-deploy.ps1 -GameDir "<game-dir>"
```

- Pass `-GameDir` explicitly and close the target game instance first. To target a sandbox directly,
  add `-Sandboxed` to both commands. Both default to Debug and Standard. For optional add-ons,
  pass `-Edition Pinyin`, `-Edition CasualtiesCraft`, `-Edition SkinSync` or `-Edition All` to both commands.
  Use `-Configuration Release` on both for a Release build.
- Development, acceptance and player ZIPs use the folder map in `tools/bundled-mods.json`.
  The core and shared libraries live in `BepInEx/plugins/CasualtiesUnknownOnline/`.
  Each mod has a sibling directory with its own DLLs, matching PDBs and notices.
  Development includes the example mod. `-Acceptance` adds the driver. Player ZIPs
  include neither. When moving to a build with renamed DLLs, follow the [update instructions](../start/install-and-play.md#install)
  before deployment to prevent duplicate plugins.
- Debug and Release both produce a matching portable PDB for each CUO assembly. These give
  [logs](../reference/logs.md) source locations without disabling Release optimizations.
  `verify-deploy.ps1` checks DLL and PDB hashes, exits `0` on success and prints `ProductVersion`.
  A `-dirty` suffix after the commit means the build included uncommitted changes.
- Machine-specific paths belong in the gitignored `AGENTS.local.md`, never in a committed file.

## Logs

| Where | What it tells you |
|---|---|
| `BepInEx/LogOutput.log` | chain loading and start-up exceptions |
| `BepInEx/logs/latest.log` | CUO's own rolling log: the session's story, runtime exceptions raised on the Unity side (`[ERR]` lines carrying `[Unity:Exception]`), and the level the `[Logging]` section sets |
| `BepInEx/logs/*.log.gz` | the previous session, compressed at start-up |

The full lookup — the shape of a line, what to search for and the triage order — is [Logs](../reference/logs.md).

## Traps

- A run with `--no-build` can report the whole suite green against an incomplete build output. When a
  run suddenly reports many "missing data file" failures, rebuild before reading the failures as a
  code defect, and always run the last full suite before a commit with the build.
- A project that fails to build leaves its consumers compiling against the last good DLL, which looks
  exactly like a new type being invisible. Check the build output before suspecting the consumer.
- `dotnet format` rewrites files. Never run it inside a review window over a frozen tree, and re-read
  a file after any external tool has touched it.
- If contract tests report missing game or Unity assemblies, check `references/` against the game
  build and rebuild. Restore NuGet packages for missing test dependencies such as `Newtonsoft.Json`;
  do not substitute DLLs from the game's Managed folder. Check both test summaries after a full run.
- Nothing in this suite is a game session. Green tests prove the logic; two real clients on screen are
  the [agent's acceptance run](../../acceptance/workflow.md), a separate step after the commit
  ([Set up a development environment](../start/set-up-dev-environment.md)).

## How you know it worked

- `dotnet build` reports 0 warnings and 0 errors (warnings are errors here).
- `dotnet test` exits `0` **and its summary names both assemblies**: the gate project's few hundred
  cases and the test project's thousands. The exit code on its own is not the signal — see Traps.
- `verify-deploy.ps1` exits `0` and its `ProductVersion` ends in the sha of the commit you built — with `-dirty` after it when the tree you built from had uncommitted work, which an acceptance run must never carry (the marker is what makes the identity honest rather than merely present).

## Related reading

- [Gates and binding rules](gates-and-rules.md) — what the gates enforce, and how to add one
- [Repository map and pitfalls](repository-map-and-pitfalls.md) — where a new file belongs
- [Review and delivery](review-and-delivery.md) — the order the commands run in, and the commit convention
- [Test parallelization](../../evidence/test-parallelization.md) — the measured classification and numbers
- [Game-update runbook](../../development/game-update-runbook.md) — what to do the day the game updates

---

[Documentation](../README.md) > [Contributing](README.md) > Build, test and deploy the plugin
