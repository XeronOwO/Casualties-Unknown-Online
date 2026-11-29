# Item and entity data commands: give, spawn and a property editor

- Status: Done — all ten acceptance rows pass on `0.1.0+35a0b14d…` (batch `20261018-s3`), and every stage of the family
  (read, write, give, summon) has landed.
- Priority: Medium-High
- Category: Command surface / item and entity state
- Source: the user's 2026-10-07 request — a Minecraft-style command family: item properties (battery charge, liquid and
  millilitres, condition, and the rest) gettable, settable, mergeable and removable, plus handing an item out and creating
  an entity.

## What it is

One command family over the game's own item and entity data:

- **Read** — `data get`, later re-read under the SNBT renderer.
- **Write** — `data set`, then `merge` and `remove`, addressing the cursor target and the host's own carried item; the
  local-scene port keeps the host's client in step.
- **Give** — handed to `done/give-item-to-a-player-command.md` once it landed, together with the cheat permission's second
  half (`review/cheat-permission-and-op-commands.md`).
- **Summon** — creates an entity through the same admission path a mod-authored entity takes.

## Where it lives

The verbs sit in the in-game console the family was built for (`review/in-game-command-console-interactive.md`), every
cheat verb passes the two-sided permission check (`review/cheat-permission-and-op-commands.md`), and the property surface
they write through is the mod content ceiling (item qualities, `useLimbAction`, the wearable set). A spawned entity goes
through `done/runtime-entity-creation-rejection.md` and `done/runtime-entity-spawn-backfill.md`; ids are addressed as
`done/id-system-namespaced-ids.md` records.

## Evidence

Batch records: `docs/evidence/acceptance/item-and-entity-data-commands-20261017-q.md`,
`docs/evidence/acceptance/item-and-entity-data-commands-20261018-q.md`,
`docs/evidence/acceptance/item-and-entity-data-commands-20261018-s2.md`,
`docs/evidence/acceptance/item-data-write-verbs-20261018.md`, and `docs/evidence/acceptance/item-and-entity-data-commands-20261018-s3.md`
(all ten rows, `0.1.0+35a0b14d`). The stage-by-stage detail this ticket used to carry is in its git history
(`git log --follow -p`).
