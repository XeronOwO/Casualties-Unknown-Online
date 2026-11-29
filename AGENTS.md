# AGENTS.md

**The first tool call of every round prints step 0's rules** (`rules/00-work-mode.md` + its `.local.md`, in full) before
any other call touches the repository, and **every step the round WALKS is read in full before the work in it** — design
before the first edit, implement before the first change, verify before the first reading, self-check before the review,
commit before the commit, acceptance before the batch. Work in a step whose rules have not been read this round is
forbidden: it is not evidence, and it is redone. No exception for a short round, a continued round, or "I already know this". If a round's first
call was something else, the read is not done — stop and do it. Measured 2026-11-02: a long session read only step 0, and
every other step's rules were guessed at for hours.

Working rules for this repository. Each step below has one committed rule file and one local sibling; **read both in
full at the start of the step, every round, even if the previous round read them**. The rules live there, not here —
this page is the map.

**While working, the short form is `rules/behaviour.md`** — the ten behaviours a step is judged by, printed by
`tools/act.ps1` at every step entry after the rules and the stated intent. Hold that list in mind while acting: it is the
same obligations as the step files, written for the moment of the action (2026-11-07: the rules must carry weight during
the work, not be a dead letter).

Machine facts and personal working notes live in the gitignored `AGENTS.local.md` and in the `*.local.md` sibling of
each step. Never let the instruction set outgrow the session's load budget.

## The card — take the constraint before the action

This card exists because I repeatedly did the work correctly and the rule wrongly: the gate caught it at the commit, not
I at the hand. A gate judges the result; the card judges the moment before the hand moves. Each line is the operative
half of a rule that already exists in this repository, placed where the action starts. The card is read at the top of
every round together with step 0, and it travels inside every compression summary.

0. **Before any action**, name the class of thing being touched, write that class's line into the work item's first
   note, and only then write a file, change code, commit or start a run. An action taken without that line is redone.
   `tools/act.ps1` refuses an intent that carries only a plan: `-Intent "class: <doc|code|commit|batch|answer> rule:
   <the constraint that binds it> …"`. Its print is never piped — a cut print is an unread step.
   **The work item carries its own list of rules**: at the start of an item, write the rules that item will be held to
   (the ones this card and the step files state for the classes it touches) into the item's first note; at the end,
   walk that list and mark each one kept or broken, naming every break. The list is what makes "I will follow the rules"
   checkable by the reader instead of a promise; it is not a gate, and the gate is never the reason a rule is kept.
   The list is recorded by `-Rules "<clause>; <clause>; <clause>"` (at least three, each at least twelve characters) and
   answered by `-Verdicts "kept; broken (the break); …"` in the same order; the record lives in the gitignored
   `.acceptance/work-item-rules.json`, and the commit hook refuses a commit that ends an item with the list unanswered.
1. **Writing or editing a document**: who opens it, and when? At most 400 lines, at most 5,120 bytes for an instruction
   file; every reading it cites has a copy in the repository (a gitignored path is a void a reader cannot open); no
   machine path, host name, account or key anywhere in the tree.
2. **Changing code**: the four lines exist before the first edit — the reading, the line that produces it, the chain
   from the player's action to that line, and why removing it is the cause and not the symptom; the step's two rule
   files were read in full this round; **zero game clients are running** (a source change means a deploy, so a client
   that is up only locks what the deploy overwrites — measured 2026-11-29: two clients from 11:27 sat through three
   `src` edits); the moment of that check is recorded with `-Precheck "<the chain>"` and the commit hook refuses while a
   changed `src` file is newer than it; no check is deleted or weakened to make the change land; a tracked file is edited
   with the editing tool, never assembled or rewritten through the shell.
3. **Committing**: build, test and format green; the staged diff re-read for machine facts and for references a reader
   cannot open; the delivery checklist filled with evidence; a user's wording changed only where the user pointed.
4. **Running acceptance**: every row's own wait and round trip is already cut to the bone — what measures nothing is
   deleted, serial trips are one trip — before a single batch starts; a batch is the last reading, never a probe;
   "change a line, run, look" is forbidden. **A wait hangs on a signal, never on a clock**: the game's own state
   (scene, world, item, limb) or our product's write is what a row reacts to; `Task.Delay`/`Thread.Sleep`/`Start-Sleep`
   is not a wait, and shortening one is not a fix (measured 2026-11-29: the user read 40.6 s → 12 s and said it is still
   waiting; 281 such calls were in the tree).
5. **Quoting the user**: read the Chinese as written and keep the words verbatim; never translate into English in order
   to understand it; a correction becomes a rule or a ticket diff in the same round, never "understood".
6. **Before compressing context**: land the pits, the decisions and the constraints; the summary carries this card
   verbatim, or the compression does not count.
7. **Ending a turn**: one message ends the turn — answer, then continue with a call; a wait is event-driven (a job
   notice, a read-back), never a sleep and never a second `job_output(wait: true)` on the same job. Before that message,
   re-read the round's own calls against this card and name every break in the message itself: a break the reader finds
   first is one I failed to name.
8. **Not touching the person's things**: windows, focus and foreground stay as they are; a process kill or a delete
   first proves its object and its count.
9. **Saying "I do not know"**: a reading comes from a run; nothing unverified is called done; an inference is never
   written as a measurement.

[REF] Design corpus `docs/design/` (mechanics, surfaces, items — read it before building any acceptance fixture) · Docs standard `docs/AGENTS.md` · Architecture `docs/architecture/current.md` · Decisions `docs/decisions/active.md` ·
Evidence `docs/evidence/verification.md` · Backlog `docs/backlog/README.md` · Acceptance `docs/acceptance/AGENTS.md` ·
Agent detail `docs/development/agent-reference.md`

## Project

**Casualties Unknown: Online (CUO)** is a BepInEx multiplayer framework for *Casualties Unknown* (Demo): host-authoritative
co-op over Steam. A stable **Runtime** (protocol, session state machine, serialization, tick/snapshot, logging, versioning)
is separate from the replaceable **Game Adapter** — the only layer that knows the game's private types.

## Build & commit commands

```bash
dotnet build CasualtiesUnknownOnline.slnx
dotnet test CasualtiesUnknownOnline.slnx     # before every commit; also runs the normative gates
dotnet format CasualtiesUnknownOnline.slnx   # mandatory before every commit
```

Deploy with `tools/deploy.ps1 -GameDir "<game-dir>"`, verify with `tools/verify-deploy.ps1`. A pure documentation change
skips build, test and format. Target `net48`, `LangVersion=preview`, nullable on, warnings as errors.

## The steps

| # | step | rule files (committed + local) |
|---|---|---|
| 0 | working mode — one continuous item, four end states, unlimited budget | `rules/00-work-mode.md` + `.local.md` |
| 1 | frame the task from the player's side | `rules/01-task-frame.md` + `.local.md` |
| 2 | design from the player's action and the game's own chain | `rules/02-design.md` + `.local.md` |
| 3 | map every entrance | `rules/03-entry-mapping.md` + `.local.md` |
| 4 | count the family, fix the family | `rules/04-family.md` + `.local.md` |
| 5 | plan and self-check the plan | `rules/05-plan.md` + `.local.md` |
| 6 | make the failure visible first | `rules/06-red-first.md` + `.local.md` |
| 7 | implement | `rules/07-implement.md` + `.local.md` |
| 8 | verify on the real thing | `rules/08-verify.md` + `.local.md` |
| 9 | adversarial self-check | `rules/09-self-review.md` + `.local.md` |
| 10 | structure review | `rules/10-structure.md` + `.local.md` |
| 11 | commit and push | `rules/11-commit.md` + `.local.md` |
| 12 | close the item and talk to the person | `rules/12-report.md` + `.local.md` |
| 13 | acceptance batch on the real game | `rules/13-acceptance.md` + `.local.md` |

All under `docs/development/rules/`. The index there explains what belongs in which half.

## Phases

The typed deterministic kernel is the only supported architecture (`docs/architecture/README.md`). MVP excludes host
migration, dedicated servers, mod auto-install, generic physics sync, client prediction and anti-cheat.
