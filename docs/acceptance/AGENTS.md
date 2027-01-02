# Live game acceptance

Use [workflow.md](workflow.md) for commands, [dependencies.md](dependencies.md)
for capabilities and [lessons.md](lessons.md) for known fixture pitfalls.
Local installation and client configuration live in the ignored
`AGENTS.local.md` beside this file.

Before running an unfamiliar acceptance-host command, inspect its options with
`dotnet run --project tools/acceptance/host -- <command> --help`. The host
handles `-h` and `--help` before dispatch, so command help has no operational
side effects.

1. Start with the player action, expected result and affected client views.
   Read the native path or design before writing the fixture. A crash,
   reconnect or new world belongs in a case when it is the behavior under test.
2. Run preflight and confirm the deployed artifact identity. Protect the
   user's clients, saves, windows and focus. Where a dependency is missing,
   record the affected case and the blocker.
   When native patches change, include contract and capability ownership checks in the focused
   test run before deployment. After a build, the standalone check is
   `dotnet test tests/CasualtiesUnknownOnline.Tests --no-build --filter "FullyQualifiedName~PatchContract|FullyQualifiedName~GameFieldContract|FullyQualifiedName~ContractDiffClassification|FullyQualifiedName~AdapterCapabilityCatalog"`.
   Confirm each client logged `Game Adapter patches installed and verified`
   before entering the world. A listening endpoint alone does not prove it.
   Require the windowed, muted acceptance profile for interactive tests.
   Initial window placement cannot protect against later game settings.
   Run data-only native controls without a window or audio output in an
   isolated copy. Verify isolation before sampling and stop on failure.
3. Reuse one pair and world across compatible cases. Undo only the known
   effects of the prior case through native commands or the driver and read
   back the preconditions. Wait for game state or a product event, with a
   bounded timeout. Keep game-thread probes nonblocking.
   Stage a runtime building on one endpoint only, then check the second
   copy through the peer's state. Spawning the prefab on both ends can
   create two independent hazards through the normal spawn relay.
4. Use code tests during development. Run focused cases for specific changes
   and the core suite for routine live acceptance and release candidates.
   Use the [runbook](workflow.md) to select core or full coverage.
   Eight minutes is the target for running the full suite routinely.
   Run it at milestone boundaries while it exceeds that target. Record
   setup and per-case costs and keep omitted cases visible.
5. Judge from the deployed build's evidence. Read the relevant client state
   and frames, record the control where it matters, and count warnings and
   errors in the case window. Observe visual outcomes from each relevant
   client without interacting with the user's windows.
6. Put the tested build, case, expected and observed results by role, verdict,
   limits and repeat steps in the [ticket](../backlog/README.md). Use
   [workflow §7](workflow.md#7-recording-results) for shared findings.
   Review local output after every attempt and retire it when its job is done.
