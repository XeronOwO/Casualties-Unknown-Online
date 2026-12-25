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

The [recorded checks](#verification-by-build) cover all ten rows on `0.1.0+35a0b14d`. The stage-by-stage detail is in the Git history
(`git log --follow -p`).

## Verification by build

- **2026-10-17, build `bb2350e76`**. Cases — 5 passed, 5 unverified. `Items recorded for <host> (1): #host-item-266 emergencylight [slot 3] condition 1`; the host's own log line: `[Items] the host's own carried inventory is registered: 1 item(s) with ids and rows at world entry.` — the record that used to be empty for a host who had not used anything yet. `Items recorded for <member> (1): #guest-item-1 emergencylight [slot 3] condition 1`; the host's log: `Registered 1/1 carried items of <member> in the transfer table (0 already registered, 0 refused by the kernel).`. The game's own `skiplayer` command applied. The host log then carries `[LayerReset] dropped the previous layer's world-rooted items; 2 item (s) remain (carried items cr)`, `Committed kernel layer advance (run 1, layer 1).` and a SECOND `[Items] the host's own carried inventory is registered: 1 item(s) with ids and rows at world entry.`.
  - Unverified — The host drops an item, points at it and runs `/data get cursor` — the row of the item under the pointer.
  - Unverified — `/data set cursor …` on that world item, read back on both peers.
  - Unverified — An id the pointer names but the record has no row for — the named refusal and nothing written.
  - Unverified — The pointer over ground, a body or a building — "nothing is under the pointer", nothing written.
  - Unverified — The id-less row (a guest's just-dropped item) — the named refusal.
- **2026-10-18, build `30dbb2525`**. Cases — 4 passed. `Items recorded for <host> (1): #host-item-277 emergencylight [slot 3] {Condition:1f,…}` — the state that used to be empty for a host who had not used anything yet. The untouched supply is the emergencylight, and the write is its captured component field rather than its condition (the same seam, the same read-back): `Components.CustomItemBehaviour.state 0 -> 3`; shows the item still in slot 3; reads `3`. The member's replay names the host as the owner through the answer's path and returns the host's value. `Items recorded for <member> (1): #guest-item-1 emergencylight [slot 3] …`.
- **2026-10-18, build `5cd3cb9f7`**. Repeat with `remote-gesture`. Cases — 9 passed, 1 unverified. `Summoned bandage (#host-item-266) at (-1.9, 502.6) with state {Condition:0.4f,…}`; both peers' `/data get id host-item-266` read `bandage [world (-1.915, 502.615)]` with `Condition:0.4f`; the host body reads `positionX -1.915, positionY 502.615` — the item lies where the host stood. `Summoned cavetick at (-1.9, 502.6)`; both censuses carry `seq=3495675332`, `id=cavetick`, `animal=True`; the host's enemy table reads `runtimeSpawns: 1`, the first enemy `prefab=cavetick`, `spawnX=-1.915 spawnY=502.615`, `runtimeSpawned=True`; the host log carries `[Enemy] host bound runtime spawn 8DF2CB8FBE68B38:74:0 (prefab cavetick).` at 09:43:36.515. The member's console history reads `Summoned bandage (#host-item-267) at (-0.1, 503.2)`; both peers' `/data get id host-item-267` read `world (-0.124, 503.18)` — created by the host at the point the member's own scene resolved; the member's body reads `positionX -0.6, positionY 501.84` after it settled away from the creation point.
  - Unverified — The layer-boundary request. The host read `runEpoch=1, layerIndex=1` at 09:47:25 while the member still read `layerIndex=0` at 09:47:32 — the stale window existed. But the request went out at 09:47:41, about 23 s after the arm and past the member's silence budget: its session had already ended and the console answered `No active session — a cheat verb needs one …`.
- **2026-10-18, build `35a0b14d2`**. Repeat with `game-console`, `net-receive-blackout`. Cases — 10 passed. `Summoned medcrate at (-15.8, 444.8)` with no position argument (the native pointer default); both censuses carry `seq=2124974029`, `id=medcrate`, creation cell `(-16, 444)`. The crate settles to `(-18.394, 431.766)` after the creation — the answer names the creation point, the census the settled pose. `Summoned bandage (#host-item-268) at (-2.3, 470.6) with state {Condition:0.4f,…}`; both peers' `/data get id` read `bandage [world (-2.288, 470.616)]` with `Condition:0.4f`; the host body reads `positionX -2.277, positionY 470.616` — the item lies where the host stood. `Summoned cavetick at (-2.3, 470.6)`. Both censuses carry `seq=2124974030`, `id=cavetick`, `animal=True`. The host's enemy table reads `runtimeSpawns: 1` with the cavetick `runtimeSpawned=True`, `spawnX=-2.267 spawnY=470.616`, health 10.29, and the host log's next snapshot to the member reads `82 enemies, 1 runtime spawns` (10:36:06). The roster refusal `the host's cheat roster (announced to this client) does not name you …`; the host log window from has no `[Summon]` line — no request, nothing created. The member left the world and the lobby (`lobby=0, role=None`), rejoined the same lobby and re-entered (`active=true, inWorld=true`). Its census then carries the row-1 `beartrap` once, `seq=2124974028` at `(0.000, 470.616)`, with the medcrate once.
  - Passed — The layer-boundary request.
- **2026-10-18, build `b1cc399ce`**. Read the item before and after merging condition 0.5 and favourited yes. Both changed from 1 and no at revision 4. A merge that also requested an absent petrol component was refused. Repeat with a valid and an invalid field together to check atomicity.
