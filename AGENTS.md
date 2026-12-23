# Working on Casualties Unknown: Online

CUO is a BepInEx multiplayer framework for Casualties Unknown. Steam sessions
and shared world state are host-authoritative. Each client owns the judgments
that depend on its player's view, input, body, and timeline. The deterministic
kernel owns replicated state, and the Game Adapter owns native game bindings.
Use the [architecture map](docs/architecture/current.md) and [design
index](docs/design/INDEX.md) for the boundaries and exceptions.

## Workflow

1. Establish the requested outcome and its scope. Read the relevant design,
   current implementation and tests. For a defect, use a reproduction, trace
   or failing test to identify the causal path. Check related entry points
   where the same invariant applies.
2. Change the smallest coherent part of the system. Preserve native game
   interaction and existing compatibility where the task calls for it.
   Record a durable decision or finding where the next maintainer will look.
3. Verify in proportion to the change. Run focused tests first. For changes
   to production code, build and run the affected suites before delivery.
   Run the full solution checks before release or when shared contracts
   change. Review the diff for scope, encoding, and machine-specific values.

Keep one ticket as the active execution unit. Continue it through implementation
and proportionate verification until it is complete. Feedback within its scope
joins the active ticket. Record unrelated feedback in its owning ticket and
queue it without switching away from the unfinished active ticket. A diagnostic
time budget is a prompt to implement or change the diagnostic approach, not a
reason to abandon the active ticket. Move to the next ticket after completion,
or after documenting a real dependency or technical blocker and its recovery
condition. Completing one ticket does not complete the overall goal.

```powershell
dotnet build CasualtiesUnknownOnline.slnx
dotnet test CasualtiesUnknownOnline.slnx
dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes
```

For docs-only changes, check links, paired language pages, and the diff.
Wait for observable completion and bound failures with a timeout. A timer
also belongs in behavior that explicitly measures or schedules time.
Keep credentials, machine identifiers and paths in ignored local files.
Use Chinese in communication with the project owner and quote their wording
verbatim. Keep user-owned windows, client processes and saves undisturbed.
For cleanup, identify the exact paths and confirm they belong to this task.
Prefer the Recycle Bin for local files. Avoid recursive deletion and complex
deletion scripts. Keep temporary test, acceptance and redirected-output files
in a task-owned location. At closeout, account for sizes and references,
retain the deciding evidence, and remove verified disposable files including
staged game copies. Never use a broad wildcard or remove a directory without
checking its contents and ownership. Moving files to a sibling archive does
not count as cleanup. Check both the remaining footprint and free space.

## Game verification

Read [acceptance](docs/acceptance/AGENTS.md) for live verification. Use
automated code tests during routine iterations. For a batch of reports,
record every case first and keep later tickets queued while working the active
ticket. Within that ticket, group related fixes and share live setups where
this reduces repeated setup, while recording each case separately. Shared
setup or validation does not change ticket order. Run the
game earlier only for evidence needed to proceed. Run core before release and the
full suite at milestone boundaries while its wall time exceeds the
eight-minute target for routine runs.
Use game state or product events for waits. Record the actual build identity
and per-client evidence. If a scenario was unverified, say what was missing.
Use the deployment tools with an explicit game install and verify the installed
artifact. Get authorization before changing somebody else's running session.
Deploying the current build to a local game install is a development or
acceptance step, not a production deployment. Do not assume CUO has a separate
production version or automatically switch the installed profile after testing.
Use the acceptance channel when live verification needs its instrumentation;
package only when the task calls for packaging or release.

## Where to look

- [Documentation index](docs/README.md) and [documentation standard](docs/AGENTS.md)
- [Architecture decisions](docs/decisions/active.md) and [implementation reference](docs/development/agent-reference.md)
- [Active work](docs/backlog/README.md) and [verification evidence](docs/evidence/verification.md)

The root and relevant directory instructions define the active workflow. The
former numbered workflow and its records are historical. Local notes supply
machine configuration. Use the current source, ticket and measured evidence
to confirm any remembered state.
