# CUO world archive: package format and world repository

Normative format contract for the CUO save system. It defines the on-disk shape only;
the code that produces and consumes it lives in
`src/CasualtiesUnknownOnline.Runtime/Persistence/` and is staged by the tickets listed in
`docs/backlog/done/save-system-mid-run-and-layer-end.md`.

Decisions 162–166 in `docs/decisions/active.md` record the user's choices that this document
implements. Where this document and the implementation disagree, the implementation is wrong.

## 1. Model

A **world** is the unit of identity. It owns one folder archive holding the current state and
N compressed archive backups — the Minecraft world layout, plus backups.

- The save system is **independent of the native `save.sv`**. CUO never writes `save.sv`, and a
  restored world never depends on it. The native file format cannot express a mid-run cut, so a
  coexistence scheme would only create two sources of truth.
- The **host is the only writer** (`AGENTS.md`: the host is the only save authority). Guests
  hold their own local settings only; they never write a world archive.
- The **world repository root** is `<CUO data root>/cuo/saves/`, where `<CUO data root>` is the
  game's `Application.persistentDataPath`. Being under the persistent-data root keeps the
  archive out of the game installation, so a game update or reinstall never touches it.
- Guests store nothing here; a guest's client-side copy would create a divergent second truth.

## 2. Directory layout

```text
<CUO data root>/cuo/saves/
  index.json                                  # world list + last-opened pointer
  <worldId>/                                  # one folder archive per world
    world.json                                # metadata: display name, times, kind, counters
    live.cuoz                                 # the current state: one ZIP archive, same file set
      manifest.json                           # (entries inside the archive)
      run.json
      players.json
      items.json
      world-entities.json
      enemies.json
      fluids.json
      world-blocks.json
      world-transients.json
      characters/<playerKey>.json
      mod-state/                              # reserved: populated by a later stage
    backups/
      layer-end-<yyyyMMdd-HHmmss>.cuoz        # ZIP archive: the same file set, one snapshot
      mid-run-<yyyyMMdd-HHmmss>.cuoz
      auto-<yyyyMMdd-HHmmss>.cuoz
    world.lease                               # which process is writing this world right now (§5)
    damaged-<yyyyMMdd-HHmmss>/                # a REFUSED live archive, kept as evidence (§6)
```

- The committed live snapshot is **one compressed archive**, `live.cuoz`. A human who needs to
  inspect or repair a world copies it and extracts it with any ZIP tool; the backup archives are the
  same shape. The writer never leaves a loose payload for the next cut to race.
- Every backup is a **single ZIP archive** (`.cuoz`) containing the same file set with directory
  entries preserved. A new domain adds a file inside the archive; it never rewrites one blob.
- `worldId` is immutable and is the directory key: `w-<yyyyMMdd>-<4 hex>`, generated once at
  world creation. `displayName` is player-facing and freely renameable; renames never move or
  rename a directory.
- `<playerKey>` is the player's **transport-scoped identity**, not a raw account id:
  - Steam transport: `steam-<steamId64>`.
  - IP-direct transport: `name-<sanitized display name>` — the mode has no account identity, so
    the display name is the only claim available.
  The two modes are distinct key spaces; a world written over Steam is never silently claimed by
  an IP-direct name collision, because the prefix differs.
- `world.lease` names the PROCESS writing the world (`<machine>:<pid>`) and the instant of its last
  write. It is not part of a backup and never travels; it is what keeps two CUO instances pointed at
  one folder from interleaving §5's transaction (§5, concurrent-host case).
- `damaged-<stamp>/` is a live archive that was REFUSED and then replaced by a promoted backup: it
  holds `live.cuoz` as evidence, nothing reads it, and no cut, prune or load ever deletes it (§6).

### 2.1 Live archive

The committed live snapshot is one compressed archive, `live.cuoz`, instead of an unpacked `live/`
folder. The archive carries the same `manifest.json` and domain entries, so §3's file contracts,
§5's stage/verify/backup/rename discipline and §6's manifest gate and salvage stay unchanged; only
the committed live form changes. `world.json`, `world.lease` and `backups/` remain as shown above
because they are repository metadata, not snapshot payload. A world written in the old `live/`
layout stays readable; the first successful save writes the archive and only then removes the
unpacked payload, so a failed migration leaves the old snapshot in place.

## 3. File contracts

### 3.1 `index.json`

`{ schemaVersion, worlds: [{ worldId, displayName, lastSavedUtc, kind, layerIndex, playerCount }], lastOpenedWorldId }`

- Written after every successful save and after a rename.
- It is a **cache for the picker**, never the source of truth: a world folder that exists on disk
  but is missing from `index.json` is still listed (rebuilt from `world.json`). A world listed in
  `index.json` but missing from disk is dropped from the list with a warning.

### 3.2 `manifest.json`

The manifest is the **only hard gate** in the whole format (see §6). It carries:

- Schema identity: `schemaVersion`, `format` (constant `cuo-world-archive`).
- Provenance: `gameBuild`, `cuoBuild`, `protocolVersion`, `contentFingerprint`
  (the fingerprint of the content set the cut was taken under: the address of every content entry the
  writing process had registered, hashed. A load compares it with the set IT materializes and reports a
  difference (§6.2) — which is what tells a loader that the world was written under content it does not
  have even when every stored content id still resolves. An empty value is "unknown", never a guessed
  one: a snapshot cut by a build with no content registry is not compared at all).
- Cut identity: `worldId`, `displayName`, `kind` (`layer-end` | `mid-run` | `auto`),
  `runEpoch`, `globalRevision`, `layerIndex`, `biomeDepth`, `cutPhase`, `savedAtUtc`.
- Integrity: `files: [{ path, sha256, bytes }]` for every file in the snapshot, and
  `checksumPolicy` so the loader knows whether checksums are mandatory.
- Provenance of the cut: `cutPhase` names the host main-thread pump seam the cut was taken at —
  `layer-boundary` (the kernel committed a layer advance) or `frame-end` (the CUO pump's last step;
  see §4) — and `saveReason` records what triggered it (`layer-advance`, `menu-return`,
  `command`, `auto-interval`, `pre-restore-backup`, `ending`). The two are independent on purpose: the phase
  says WHICH seam, the reason says WHO asked.

### 3.3 `world.json`

Player-facing metadata that must survive without reading the whole snapshot:
`worldId`, `displayName`, `createdAtUtc`, `lastSavedUtc`, `lastKind`, `layerIndex`,
`playerCount`, `runEpoch`, `saveCount`, `backupCount`.

### 3.4 Domain files

`run.json`, `players.json`, `items.json`, `world-entities.json`, `enemies.json`,
`fluids.json`, `world-blocks.json`, `world-transients.json` — one file per domain table. The DTOs
are Runtime types mirroring the typed kernel checkpoint (the wire DTOs a late-joining guest
receives, so a restored host holds exactly what a join would have given it) and are mapped in
Runtime; the `CasualtiesUnknownOnline.GameState` project stays dependency-free and never learns
the format.

**Every payload file's root is a JSON array of entries**, and the decoder is handed ONE entry at a
time: that is the seam §6's per-entry salvage runs on, so a single unmaterializable row — an item
definition or prefab a mod update removed, an unmappable id — is skipped by itself. A file whose
root is not an array is a whole-file defect, never guessed at. A single-record table (a character
file) is therefore an array of one entry; `run.json` writes one row per shape it carries (below).

**Tables with several shapes write typed rows.** `world-entities.json` uses `trap-consumption`, `building-health`,
`opened-entity` and `trap-state`. In `enemies.json`, `enemy` carries the kernel fact and optional `placement`
(spawn hint, position, rotation). `removed` keeps a terminal ID. An in-layer `roster` row records the complete
live count, including zero. A single-shape table writes its row type directly.

`run.json` carries two kinds: **`run`** (the kernel baseline) and **`native-run-fields`** (the run
values no CUO domain owns — the run clock base and the recipe table's unlock state), and the native
row is the shape §6's "a dropped field must be named" rule reads: a snapshot without it is restored
with the live clock and recipe state, and the report says so. The kernel row's
`lootRarityMultiplier` / `trapRarityMultiplier` are the world-generation inputs the game accumulates
once per layer (`WorldGeneration.cs:1061-1062`, `:4174-4177`); a cut STAMPS the cut instant's values
onto that row, because a mid-run cut is taken inside the layer the row describes, and the row is what
a peer that later generates the layer is handed. They are part of the baseline, not decoration: a
guest that generated with the game's fresh `1f` would build a different layer than the host's
(S3.4). `run.json` is still ONE file whose root is one entry array — the two rows are typed rows of
the same file, exactly like `world-blocks.json`'s `block-state` and `native-block-damage`.

The `native-run-fields` row also carries an OPTIONAL `layerTimeSpent` — the layer's own
radiation-timer accounting (`WorldGeneration.world.layerTimeSpent`, the value the game's line
condition compares against `maxTimePerLayer`, `WorldGeneration.cs:860-861`). It is recorded by a
MID-RUN cut only: a `layer-end` cut names a layer that is regenerated, so its timer belongs to the
new layer and the encoder leaves the property out. A recorded value makes a continued run RESUME
the radiation line's countdown instead of restarting it, which is what the native continue does (its
own save carries no such value). The write cannot share the clock base's own seam: the game zeroes
the timer on the first line of `FinishWorldGeneration` (`WorldGeneration.cs:3609`), which runs AFTER
the native save slot, so a value written there is erased. It lands one seam later, at the world-entry
edge, as soon as the game reports a live, non-generating world (`TryWritePendingLayerTimer`).
The LIMIT is deliberately not
carried — the game recomputes `maxTimePerLayer` from the restored run settings, so shipping it would
be a second carrier for a value the restored baseline already determines. The property is absent, not
null, when nothing was recorded: the decoder tells "the cut recorded no layer timer" from "it
recorded one" by the property's presence, and the restore then keeps the game's own timer and names
the gap.

`world-blocks.json` is the in-layer block diff, and its rows carry `kind` (`block-state` |
`native-block-damage`) with the row's wire payload: `blockState` is `{x, y, block}` — a block whose
id differs from the generated baseline, mined, destroyed, built or reverted — and
`nativeBlockDamage` is `{x, y, damage}` — the accumulated damage of a block that has NOT broken yet.
The cell is the identity of every fact, so no offset or instance id is stored.
`world-transients.json` carries the transient set the cut captured, keyed by `kind`: `keypad`
carries `{position, code}` and `geyser` carries `{position, liquidType}` — both DECIDED values that
must be carried and never re-rolled — and `radiation-line` carries `{active, timeGone}`. The
payloads are the same wire DTOs the late-joiner snapshot already sends, so a restore hands the
existing appliers their own shape instead of introducing a second validation path. A layer-end cut
records no in-layer fact at all — the layer it names is regenerated from the run baseline — so both
files are empty arrays for one, and the encoder writes that empty form regardless of what a caller
gathered. The same rule covers `items.json` and `world-entities.json`: a WORLD-ROOTED item row (a
ground item, and everything inside a container that lies on the ground) and every per-entity row (a
consumed trap, a trap-state fact, an opened lockable, a building-health record) describes the layer
being replaced, so the encoder drops them for a layer-end cut, names the count in the log instead of
trimming a caller's rows silently, and keeps what does cross the boundary — for items, the carried
records (and their contents) and the terminal tombstones, because those do describe the world the
restore builds. The item rule uses the very predicate the layer-boundary reset uses
(`ItemLocationChain.IsWorldRooted`), and the world-entity rule is the boundary reset's own set: the
two can never disagree about what "in the layer" means, and a later guest join cannot be handed a
kernel checkpoint whose per-entity facts describe a layer the world no longer is. A produced
`layer-end` archive therefore holds only boundary-crossing item records and no in-layer fact at all,
which is exactly what a restore of one can give back. The enemy and fluid tables are deliberately NOT
part of that rule: a layer boundary resets their LIVE rows (§3.4), and a live enemy row and a fluid
chunk both describe the layer being replaced, so a `layer-end` restore drops them the same way it drops
the world-rooted item rows and the per-entity facts (the enemy TOMBSTONES are terminal facts and stay —
a killed enemy never comes back). A `layer-end` restore therefore also runs the two host-local kernel
resets; the mechanism and its red/green pair for the live path are in
`docs/backlog/done/save-mid-run-consistent-cut.md`, and decision 174 records the rule.

The game's own `WorldGeneration.world.blockDamages` list is the ONLY partial-damage table there is:
CUO keeps no registry beside it, and the partial block damage has no Runtime half in the fact port
either. Its rows carry their own kind — `native-block-damage` — because only the Game Adapter can
read and write that list, and the bound it obeys is the game's own: 128 entries with the game's own
oldest-first eviction (`WorldGeneration.cs:732-737`). The late-joiner snapshot is read from the same
list at send time, so a member's set fits its own identically-bounded list by construction — the two
bounded sets that used to disagree about which cells they held are gone, because there is only one
set. Reading the native tables is all-or-nothing and can FAIL: they exist only while a generated
world object does, so a reader that met no world reports that instead of an empty list, and the cut
is REFUSED rather than writing a snapshot whose damage table would read back as "no cracks"
(`NativeWorldFactCapture`). A build that predates this writes a `block-damage` kind for the CUO
registry that no longer exists: the reader treats it as an unknown kind and SKIPS it by name (§6),
while the same archive's `native-block-damage` rows still restore. An older archive therefore
degrades in a named way rather than being refused, which is why the manifest `schemaVersion` did not
move.

`characters/<playerKey>.json` holds one player character per file (an entry array of one), in the
native `SaveInfo` shape plus CUO extensions. It is the ONLY persistent copy of a character: the
pre-archive reconnect store (`CasualtiesUnknownOnline.character-data.bin`,
`Session/CharacterData/CharacterDataFileStore`) is retired (decision 178), and the in-memory
`CharacterDataStore` is filled by the live 1 Hz reports and by a restore's claim, never reloaded from
disk. A save writes one file per member PRESENT at the cut; a stored key nobody claims at
restore time means that player is absent from the session and joins as a new character with fresh
starting supplies (decision 162) — the file stays in the archive for a later claim. A key TWO present
peers claim is a different fact and is REFUSED, not handed to one of them (decision 177): IP-direct
keys a character by display name and that mode deliberately allows duplicate names, so the claim
verdict is three-valued and a refusal is named in the restore's account. The character's
`position` is a claim about the layer the cut NAMES, and the cut kind decides whether that claim is
real: a `layer-end` cut names the layer being entered, which the restore REGENERATES, so a position
captured while the body still stood in the layer being left is DROPPED at that restore (the native
save carries no position at all and the game places the body itself); a mid-run cut names the layer
its bodies stood in, so its position is the one to restore. Restoring the LOCAL player's own file is
the adapter's job and not the Runtime's — it is handed back with the continue outcome and queued on
the same local restore path a next-level respawn uses (decision 170).

**A cut writes ONE placement per item id.** The two carriers state different halves of one fact: the
kernel checkpoint's item rows own WHO holds an item (and what contains it), and this file owns the
body SLOT it occupies. They are written at different moments — a mid-run cut's host character is a
live capture while a member's file is its last 1 Hz report, and a native pickup or drop reports the
ITEM fact at once while `Body.PickUpItem`/`DropItem` do not fire the immediate character re-report
(`OnInventoryChanged`). A cut landing inside that window would store one id in two places, and the
restore applies both halves independently: a carried row the body's file does not carry becomes a
phantom nothing ever materializes, and a body item the kernel placed in the world becomes a second
object under an id that already exists. The cut therefore reconciles the member files against the
checkpoint before the payload is encoded (`CutCharacterPlacement`): an id the kernel places outside
that body (world, another owner, a limb, terminal) is REMOVED from the file, and an id the kernel
holds for that body but the file is missing is ADDED from the kernel's own row — at the kernel's
slot when it states one, and with slot `-1` (unplaced) when it does not, because a pickup command
carries no item data and its row keeps the world item's `-1`. The file's own slot always stands where
it has one (the body's local fact), an id the kernel has never judged is left exactly where the
report put it (the report is then its only carrier, the same rule the restored-id seed follows), and
the cut names what it corrected: a line per correction in the log, and the NET count (ids added and
ids removed, never one per action) in the cut report. A file the cut cannot attribute to a peer is
left untouched and named, never guessed at. One kind is an explicit exception to the removal half: a
`layer-end` cut is taken AFTER the layer-boundary reset dropped the replaced layer's world-rooted
rows, so a bound id the file still carries but the kernel no longer names falls under the
"never judged" rule and stays. That is deliberate — the layer it lay in is being replaced, and
removing the body copy would destroy the item rather than move it. The file's identity is its NAME:
the embedded `ownerSteamId` is the reporter's own value (0 for a report that never carried one) and
is never read to decide whose character a file is.

The character file also carries the **native character fields** the game's own save kept for one
character (`CharacterDataMsg.NativeFields`, decision 171): the body's happiness history
(`Body.lastHappiness`), the per-run calorie counter (`PlayerCamera.caloriesConsumed`) and the wound
window's `cInfo` (the height/age/id/version `WoundView.SetCharDetails` writes). They are read off the
live scene at the same instant as the rest of the snapshot — the host's own at the cut, a guest's at
its 1 Hz report — and the read is all-or-nothing: it spans three objects, so a read that met a body
but no camera describes no coherent instant and captures nothing rather than zeros. A snapshot the
restore cannot fully put back is NAMED, never silently defaulted: no sub-message at all, a happiness
history that is not the game's own ten-value window (the game averages all ten slots and reads slot 9
for its last-chance evaluation, so a prefix write is a broken history), or a details array that is not
the four `SetCharDetails` takes. That floor exists because the game skips its own fresh
character-details roll when a run is continued (`PlayerCamera.cs:726-729`) — the alternative is a
continued character that quietly shows 0 cm / 0 y / #0 and a zeroed calorie counter.

The same sub-message's `cInfo` has a second reader while the game runs: the remote medical
panel's identity header shows the VIEWED player's four values, taken from the viewed client's
snapshot (`RemoteMedicalHeader`, GameAdapter). The native panel is the only carrier of a live
character's identity — `SetCharDetails` writes it once per character — so a borrowed panel answers
the local snapshot's own read with the values it remembered for the viewer rather than with what
it currently displays, and the close writes them back through the same native entry (unless the
panel was re-authored in the meantime: that newer write stands). The other native reader that
assumes the header describes the LOCAL character is the game's own save, which copies `cInfo` into
`save.sv` (`SaveSystem.cs:172-175`); the adapter's `RemoteMedicalNativeSaveIdentityPatch` runs that
save inside a window that shows the viewer's own values. The wire is unchanged: the values already
ride every successful 1 Hz capture (a failed live read carries none), so the panel needed no new
member.

`mod-state/` is reserved and empty until its own stage.

JSON is written with `System.Text.Json` (Runtime-owned package), UTF-8 without BOM, indented,
keys in a stable order, floats round-trip safe. Enum-valued fields (an item location kind, a trap
phase) are written as numbers; the format's own enumerations (cut kind, checksum policy) use their
documented spellings. Compression is ZIP (deflate); no extra runtime package is needed because
`System.IO.Compression` ships with net48.

## 4. Cut phases

A save is a **consistent cut**: it must not interleave with a command batch or a frame flush. The
capture seam runs on the host main-thread pump and reads one frozen revision; `cutPhase` in the
manifest records which seam the cut was taken in so a restore can prove what it holds.

There are exactly two seams:

- `layer-boundary` — taken when the kernel COMMITS a layer advance (the host's generation
  boundary). The cut therefore holds the run baseline of the layer being entered: the layer index
  and the generation random state a restore must replay to regenerate the same layer. Taking it
  before the commit would store the previous layer's baseline and regenerate a different world. A
  layer-end cut records no IN-LAYER fact (§3.4), so no in-flight state can be lost by one and the
  transient policy below does not apply to it — but it DOES carry the native run fields, because the
  run clock and the recipe unlocks outlive the layer. Its native reads are narrowly scoped for that
  reason: it takes the run fields only and never touches the keypad table, whose capture ROLLS the
  codes the game has not decided yet.
- `frame-end` — the CUO pump's LAST step (`GameAdapter.Update`, after every domain update and
  after the frame's drop/break flushes): the one point where no CUO command batch is mid-commit and
  no CUO frame flush is mid-send. What makes the cut a consistent one is not Unity's frame boundary —
  the game's own scripts may run before or after this pump — but that the whole cut is ONE
  synchronous read taken between those seams, so it can never straddle half of a batch or half of a
  flush. Both remaining triggers ARM a cut and are taken here, never inside the callback that asked:
  - the `/save` console command (a command runs inside the game's input handling, where a cut could
    read a half-applied frame), and
  - the deliberate return to the main menu by whoever OWNS the world — a host or a solo player (solo
    carries no session role, so it is its own save authority; a guest returns without a cut) — a full
    mid-run cut, because every world object is still alive at that moment. The leave happens AFTER the
    cut; leaving first would destroy the world the cut has to read. If the cut cannot be written (no
    run baseline, an unreadable native table, a failed transaction) the leave still happens, the
    previous snapshot stays intact, and the reason is logged and shown — never a snapshot whose
    tables read as empty. A TUTORIAL entry owns no archive at all (`TryBeginRun(isTutorial)` releases
    the previous run's identity instead of creating a folder): the game generates it with
    `biomeOverride == Tutorial` and disables its own save surface there, and an archive is what the
    Continue entry opens.

**The cut waits for its in-flight state.** Some live operations span frames and only reach the
kernel through the very flush they are waiting for: a local break holds its report one frame for the
drops' `Item.Start`, a destructive trap holds its event two frames for the death branch's drops, a
drop holds its report one frame for the throw velocity. Capturing those states is impossible — their
items do not exist yet — and dropping them would lose items, so an armed `frame-end` cut is
DEFERRED: the request stays armed and the seam retries, bounded by
`WorldCutDeferral.MaxFrames` (eight pump frames). A state that outlasts the deadline (a
stuck pending record) is NAMED in the cut report instead of starving the request.

Every other in-flight class has an explicit row in `WorldTransientPolicy`: `capture` (the world fact
the cut carries as data — the decided keypad/geyser/radiation values), `resolve-before-save` (the
three frame windows above), or `drop-with-log` (the state's world effect is already a kernel fact,
or the restored world re-derives it). Each row also declares whether CUO can COUNT it at the cut:
an `Observed` row is named with its count, while a `Standing` row (the game's crafting coroutine,
item velocity, the run clock, the earthquake timers) has no CUO counter, so every cut names the
CLASS without claiming a count — saying nothing about a class that a restore cannot carry would be
the silent loss this table exists to prevent. A class the cut does not carry is named in the report
(§6); an owner that reports an undeclared class REFUSES the cut, because a snapshot whose in-flight
state is unaccounted for is exactly what §6 forbids.

The host's **Continue entry** (the native `PreRunScript.LoadRun`, decision 165) opens the world
`index.json`'s `lastOpenedWorldId` names, and the newest world when that pointer is missing or
names a folder that is gone. There is no picker yet; choosing among worlds is the management
surface a later stage owns.

## 5. Write transactions

Every save is a transaction; a crash can only leave the previous snapshot intact.

```text
stage:   write <worldId>/.staging/  (manifest last, after all payload files)
verify:  re-read every file and compare against manifest checksums
backup:  ZIP .staging/ → <worldId>/backups/<kind>-<stamp>.cuoz.tmp → rename to .cuoz
live:    ZIP .staging/ → <worldId>/live.cuoz.tmp → reopen and verify → rename to live.cuoz
commit:  if an old live.cuoz exists, rename it to .previous/live.cuoz
         then delete .previous/ and the migrated live/ folder; refresh index.json
```

- The staging directory is always inside the target world folder, so the final rename is a
  same-volume metadata operation.
- `live.cuoz` is replaced only after the backup and the new archive both verify, so a crash between
  any two steps leaves either the old snapshot or the new one — never a half-written world. A world
  written in the old `live/` layout is read through the compatibility path; the first successful
  archive save removes that folder after the commit.
- A leftover `.staging/`, `live.cuoz.tmp`, or `.previous/live.cuoz` from an interrupted run is
  detected at load: the temporary archive and staging are discarded, the previous archive is
  restored, both with a warning.
- The world folder has **one writer**, and the folder — not the process — is what that rule protects
  (`WorldLease`). Every write refreshes `world.lease`; a write that finds a lease another process
  refreshed inside a 30-minute window AND whose owner is a live process on this machine is REFUSED with
  the holder named (`SaveWriteResult.Failure.LeaseHeld`), because two instances would stage into one
  `.staging/` and each rename `live/` aside — the loser's snapshot deleted by a commit it never saw. A
  lease nobody refreshed for that window, or one whose owning process is gone, is taken over with a
  warning: a heartbeat is not evidence of life, and a host that crashed a minute ago must not lock the
  world for the rest of the window. The window is three times the DEFAULT autosave interval (ten minutes),
  so a host running the defaults refreshes its lease long before it could look stale; a longer configured
  interval can outlast it, which is why liveness — not the heartbeat alone — decides a takeover.
- The lease has four answers beyond the refusal, and each one exists because the alternative would
  refuse a legitimate writer: a lease **this process already holds is refreshed**, never refused (a menu
  return and the later Continue are the same writer by construction); a lease file that cannot be READ
  names no live writer, so it counts as stale; a lease file that cannot be WRITTEN is not a refusal at
  all — the folder being unwritable is the write transaction's own failure, reported under its own step
  name; and a clean shutdown releases the lease it owns, never one another process has taken over. The
  rule protects the FOLDER, so it covers the same machine twice, a copied folder and a folder over a
  share, and the refusal reaches the player through the cut report the console already renders.
- A save directory that cannot be used is an ANSWER, not an exception: a read-only folder, a drive
  that went away and a file where the root should be all leave the session playable with the failure
  logged (`WorldCreateResult.Failed` / `SaveWriteResult.Failure.StageFailed`), because these paths run
  on the game's main thread inside the run's own start and pump.

## 6. Restore and repair semantics

Decision 163: restore minimizes loss, and salvage is **per entry, not per domain**.

- **The OPEN seam is its own object.** `Runtime/Persistence/SaveArchiveManifestGate` reads the entries out of a one-file archive or an unpacked `live/` folder, applies the manifest gate and the checksum policy, and answers "sound snapshot or this damage". It is one gate for both shapes because what a snapshot IS must not depend on where its bytes live; it also validates every archive entry name through `ArchivePathPolicy.ValidateArchiveEntryName` and refuses an archive whose paths repeat, since duplicate ZIP names cannot say which bytes a file is. `SaveArchiveReader` keeps the decisions (which source to try, repair mode, backup fallback) and hands domain entries to `SaveSalvagePass`. The split is what removed its 619-line debt entry.
- The **manifest is the only hard gate**. If `manifest.json` cannot be read or parsed, the archive
  is *damaged*: it is never silently loaded. The loader falls back to the newest backup archive
  whose manifest reads, and reports the fallback loudly.
- **The manifest's `kind` and the payload must agree.** A `layer-end` cut records no in-layer fact
  (§3.4), so a snapshot whose manifest names one while `world-blocks.json` or
  `world-transients.json` carries rows is self-contradictory: applying them would graft one
  layer's mutations onto the layer the restore regenerates, and dropping them quietly is exactly
  what this section forbids. Such a snapshot is REFUSED as a whole.
- A refusal IS backed by a backup retry, at both levels. While the MANIFEST is read, the reader opens
  the newest backup whose manifest reads. A **decode-level** refusal — the manifest read fine, but the
  payload decodes into a self-contradictory snapshot, or the run baseline cannot be read — happens
  after that fallback returned, so the restore walks the world's backups itself
  (`WorldRestoreRecovery`), newest first, skipping the one the load already used, and takes the first
  that DECODES. The one it takes is then **promoted** (`WorldBackupPromotion`): the refused archive is
  moved to `damaged-<stamp>/live.cuoz` untouched, the snapshot about to be replaced is copied into
  `backups/` as the pre-restore copy, and the backup archive is copied to `live.cuoz` through a
  temporary name and reopened before the rename. Without the promotion the very next cut would rename
  the refused archive to `.previous/` and delete it — the evidence of what went wrong destroyed by an
  autosave. Nothing is moved until the promoted archive opens and carries a manifest, and a promotion
  that cannot finish puts the preserved archive back and refuses. When no backup decodes, the continue
  is refused with the reason it already had and the folder is left exactly as it was found.
- **A restore the PLAYER chooses is the same promotion with a different trigger** (decision 198). The
  Worlds page lists a world's archives and restores the one the player picks, and the archive is put
  through the reader's manifest/checksum gate BEFORE anything is replaced: a package that cannot be
  opened is refused while the working snapshot is still `live.cuoz`, instead of being promoted over it
  and discovered at the next Continue. The replaced snapshot is copied as the pre-restore backup, the
  chosen archive becomes `live.cuoz` through a temporary rename, and the restored world becomes the
  Continue target (restoring a world is also choosing it). Only the fate of the replaced archive
  differs from the recovery: a REFUSED snapshot is kept as `damaged-<stamp>/live.cuoz` evidence, while
  a snapshot the player deliberately stepped back from is already in `backups/` as that pre-restore
  archive and is swapped out through the writer's own `.previous/live.cuoz` (removed once the new
  snapshot is in place) — a `damaged-` folder per restore would accumulate one full snapshot each time
  under a name that means "refused" and that nothing in the layout ever deletes. If the pre-restore
  archive could NOT be written, the archive is preserved after all, because then it is the only copy.
  A player-chosen restore runs only while no world is loaded and no other CUO process holds the
  world's lease (§5): it replaces the very archive a running world plays from. It participates in the
  retention policy of §7 like any committed write.
- If the manifest reads, the load proceeds in **repair mode**. Per domain file:
  - An unreadable domain file is skipped with a warning; the other domains still load.
  - A readable domain file is decoded **entry by entry**: an entry that cannot be materialized —
    unknown content id, prefab or template removed by a mod update, unmappable id — is skipped
    with a per-entry warning, and the remaining entries of that domain still apply.
- Repair mode never regenerates the layer, never changes `layerIndex`, and never writes over the
  player's current progress. It converges on the same world, minus the entries it names.
- Every skipped entry, every fallback and every mismatch is surfaced in-game (not only in the log):
  the count per domain, the reason, and the affected content id. Silent loss is forbidden. The surface
  is the command console the cut report already uses (decision 179): a resolved Continue attempt raises
  a `WorldRestoreReport` — disposition `Refused` / `Applied` / `Abandoned`, a one-line summary, and the
  itemized account — and `CommandConsoleService` prints the summary as the ONE notification while the
  itemized lines (each skipped content id, each refused claimant, each native field the body cannot
  take, the backup a load fell back to) go into the history behind it, marked not notifiable so a
  damaged restore stays one announced event instead of a burst. A refusal that reaches no surface is
  the failure this rule exists for: the player clicks Continue, the run does not start, and nothing
  says why.
- **Every save event is diagnosable from ONE log line.** A cut logs its trigger, kind, cut phase, world
  id, revision, layer and per-domain record counts; a restore logs the same domains in the same
  vocabulary (`WorldSnapshotCounts`) beside its own account — so "the restored world is missing rows"
  is a comparison of two lines instead of a code change, a deploy and a reproduction. Both sides count
  the rows the ARCHIVE holds, never the writer's input: a layer-end cut drops its in-layer rows by
  design, so the cut's counts come from the encoder's own output while the restore's come from the rows
  it decoded out of that same archive. The lines the format layer writes for ITS passes (the opened
  snapshot, the salvage pass) stay as they are: those report the pass, this one reports the cut or the
  restore.
- **A restore has halves in time, and the later ones report too.** The Continue click applies
  the kernel checkpoint and the Runtime fact tables; the values only a live world can take (the
  block diff, the game's own partial-damage list, the decided keypad/geyser values, the radiation
  line, the restored per-entity facts, the run clock base, the layer timer and the recipe unlock table)
  are written at
  the world-entry seam afterwards — the layer timer only there, because the game zeroes it on the
  first line of `FinishWorldGeneration` (`WorldGeneration.cs:3609`), after the native save slot —
  and a mid-run cut's restored item set is reconciled a frame after
  the generation-finished edge. Every half travels back to the caller that started the restore
  through `WorldRestoreAudit`: the Runtime table's per-row apply counts AND each live-world write's
  refused counts, so a restore can never be reported as a success while the game's own bounded
  (128-entry) table refused a row. A half that will never arrive is accounted too, not waited on:
  when the session ends before the world-entry seam, each owner releases its own arm and reports it —
  the world-entity facts from `WorldEntityKernelProjection`, the restored items from `ItemService`,
  and the world-fact/native half from the save layer, which is the only holder of both the tables'
  stamped attempt and the adapter's unstamped handover. Every contribution names WHICH half it is
  (`WorldRestoreHalf`) and counts at most once, so one arm released along several paths (the seam
  wrote it, then the session ended) cannot complete the account in place of a half the restore still
  owes. A snapshot that carries no native run-field row is named in the
  same account rather than silently continuing with a clock that restarts at zero and every recipe
  re-locked; a recipe row whose index no longer exists in the live table is refused by name and
  leaves that recipe's live state alone.
- **A dropped in-flight class is reported at the CUT.** Deciding a class `drop-with-log` means the
  player is told what the cut left behind and why (§4): the cut's report names the count and the
  class for every row a CUO owner counted, names the `Standing` classes it can never carry, and
  names a pending window that outlasted the deferral deadline. The command console renders that
  report for the cuts the player asked for, and the log keeps every trigger. A cut that cannot be
  written at all (no run baseline, an unreadable native table, a failed transaction) is reported as
  a refusal with its reason instead of silently writing nothing.
- **Load twice = same world.** Restoring an already-restored snapshot is idempotent; validation
  applies the same dedup and exactly-once rules as the live restore path.
- **A stored character goes to exactly one present claimant, or to nobody.** The claim is three-valued
  (decision 177): a key no present peer claims is decision 162's absent player (a new character, the
  file kept for a later claim, NOT damage), while a key TWO present peers claim — an IP-direct session
  keys by display name and allows duplicate names — is refused for both of them, and so is a whole
  snapshot whose key space differs from the live transport (a Steam world opened over IP-direct). Both
  refusals DROP a character a present player may have earned, so both are named in the restore's
  account — the `WorldContinueOutcome` summary the continue caller logs — rather than left to the log.
  The same rule governs the WRITE side: a key that two present players who BOTH carry a snapshot map to
  is carried by no file at all and the cut report names the players who share it, because a file under a
  shared key could later be claimed by the wrong player (a cut that wrote one anyway was refused
  outright by the writer's duplicate-path guard, naming no cause). A same-named player who reported no
  snapshot is not a sharer — that character really is the only one that exists, so it is written.

### 6.1 Where a restored cut lands in the live world

A restore does not hand the world back to the game that wrote it: the Continue click runs before
the scene loads, so the kernel checkpoint and the Runtime-owned world-fact tables come back at the
click, the game regenerates the saved layer from the restored run baseline, and the in-layer facts
are then written onto that fresh copy. The seams are fixed and different on purpose:

- **Runtime world facts** (the block diff, CUO's partial damage, the radiation line) are in the
  Runtime tables at the click — a level-end cut carries none of them, so a layer-end restore leaves
  the normal layer lifecycle alone. A cut that DID carry one marks a **pending live-world replay**;
  the adapter's world-entry hook (the host's first frame after the generation completed, the same
  seam the world-entry broadcasts use) reads and clears it.
- **Native world facts** (keypad codes, geyser liquid types, the game's own `blockDamages` rows)
  are held by the adapter from the handover until that same edge, because the entities and cells
  they belong to exist only after the generation created them.
- **Order inside the edge is load-bearing**: the generated baseline is captured first (it is the
  reference the diff is measured against), then the restored facts are written, then the world-entry
  keypad/geyser broadcasts go out — the peers must receive the restored values, not freshly rolled
  ones. The **layer-boundary reset is skipped** for that generation: the restored tables ARE the
  restored layer's facts, not a previous layer's leftovers.
- **Restored world items reconcile against the regenerated layer.** A mid-run (or autosave)
  cut's world-item set is the truth for the layer the host regenerates: the kernel restore
  puts it back and marks a pending item reconcile, which suppresses the normal generation
  publish. Without that, the objects the game just generated would be published under fresh
  ids beside the restored records — two item families at one physical spot, and a duplicate
  next to the ground copy the player's restored inventory claims. The reconcile runs ONE FRAME
  AFTER the generation-finished edge, at the same moment the normal publish would
  (`GeneratedItemAuthority`), because corpse loot spawns in `CorpseScript.Start` after the
  edge: it binds a matching local object to the restored id, materializes what the generation
  did not create, destroys the standalone leftovers the cut never described, and verifies each
  write by looking the restored id up in the live scene (a refused entry is named, never
  silently dropped). It is ONE of a mid-run restore's live-write contributions, and the report
  waits for all of them before it is raised — the world facts and the restored world-entity facts
  at the world-entry seam, then this item reconcile — because each is a separate writer with its own
  handover and its own refusal account. The halves are the writers that are ACTUALLY armed when the
  click returns (`WorldRestoreApplier.LiveWorldHalves`: three with both halves armed, one when
  neither is — a layer-end cut, whose world-entity rows and item rows both describe the layer being
  replaced and are dropped before the audit begins), never the cut kind alone, so a composition
  missing one writer cannot leave the restore awaiting a report that will never come; and a restore
  reports exactly once, because the world-entry seam runs the replay again on every later generation
  and a completed restore must not be re-reported. The generation a restore drives is
  also the one generation whose layer-boundary table reset is skipped: the restored set IS that
  layer's world table, and the suppressed publish would not rebuild it.
- **An APPLIED item's row crosses a cut, and its limb is part of the row.** An item the game turned
  into a limb component (a splint, a carcass splint, a tourniquet) is in no inventory and on no ground:
  its kernel location is `Applied`, naming the owner of the limb and that limb's index
  (`ItemLocation.Applied`). It travels in `items.json` like every other item row — the wire form gains
  `WireItemLocationKind.Applied` with `WireItemLocation.limbIndex` — and a layer-end cut writes it,
  because `ItemLocationChain.IsWorldRooted` answers false for it: the item crosses the boundary with
  the body exactly as a carried one does. The limb is REQUIRED, not defaulted: limb 0 is the head, so a
  row whose `location.limbIndex` is absent is malformed and the decoder SKIPS it by name
  (`KernelWireMapper.FromWireLocation`) instead of reading it as the head. A restored applied row is
  NOT a world object — `RestoredWorldItemSet` filters on `World`, so the world-item reconcile never
  sees it, and a peer's projection emits neither a world clone nor a carried fact for the apply (the
  clone converges from the owner's 1 Hz character snapshot, exactly as a consumed item's does). The row's
  DURABILITY after the apply is written by that same 1 Hz capture and by nothing else
  (`AppliedItemConditionProjection`, the design's §6.1 seam): the component's own `condition` field is the
  scene's live copy — the game's `Update` writes it every frame — and the capture is the one seam that
  carries it to the durable row, so an applied item's stored condition trails the component by at most the
  step the projection applies (0.01) instead of freezing at the value the apply wrote.
- **The restored ids resume every counter there is.** An item instance id is
  `(counter << 32) | account-low` and the counter is per PROCESS, so a world continued in a new process
  would allocate from zero again while the restored scene already holds the archive's ids — the first
  allocation then re-issues a live id (the kernel refuses the duplicate spawn, and one id ends up on two
  scene objects). An archive states those resume points in TWO places, and the rule reads BOTH: the
  checkpoint's item rows, and `characters/<playerKey>.json`'s carried ids (the live 1 Hz report writes
  them while the kernel's separate carried-registration cadence has not caught up, so inside that window
  the character file is an id's only carrier). `WorldRestoreApplier.TryApply` is the one seam that holds
  both, so the seed runs there — after the kernel restore, before the generation that can allocate — and
  hands the union to `ItemIdCoordinator` through `IRestoredItemIdSeed`: each id space resumes from its own
  maximum (the LOCAL space on the spot, since there is no grant to itself on the wire; a member in the
  session is granted the raised value there and then, because the restored character it is about to
  receive carries those ids). There is ONE namespace: a second, synthesized one used to exist for the ids
  a host-side removal award minted, and it is gone with the award — an applied item keeps its id across the
  round trip, so nothing host-side mints an id of its own. The marks are facts about the world, not about
  the session, so they outlive a lobby (a host may continue the same world in a new one).
- **A restore compares the applied family's two carriers and NAMES a disagreement.** Which item is
  installed on a limb is the ITEM ROW's fact (`items.json`) and that the component is there is the LIMB
  ROW's (`characters/<playerKey>.json`); the two are bound by `(owner, limb, definition)`, because one limb
  legally carries a splint and a tourniquet at once. The restore is the only moment both are known in full,
  so `RestoredAppliedItemAudit` runs there — after the kernel restore and after the characters are bound —
  and it only ever REPORTS: a component with no row (an id nobody recorded, so taking it off will create a
  new item) and a row with no component (an item the world says is installed on a limb that does not carry
  it) each reach the log by name, and nothing is moved or ended, because either carrier could be the stale
  one and picking a winner would rewrite a world the player saved. The same rule is enforced at the two
  gestures that read both carriers: a removal refuses and names the divergence rather than minting an id for
  a component no row names, and the take-off's own id lookup does the same.
- **Restored world-entity facts land at the same seam — for a cut that describes the layer being
  restored.** The kernel's per-entity facts (consumed traps, the durable trap-state machine, opened
  lockables, building health) have two landing moments, and ROLE decides which one: a guest restores
  a checkpoint onto the world the host already generated, so `WorldEntityKernelProjection` raises its
  flat fact lists immediately; the host/solo side restores at the Continue click, when the only world
  alive is the layer being REPLACED, so the projection HOLDS the facts
  (`IRestoredWorldEntitySource`) and `RestoredWorldFactReplay` writes them at this seam through the
  same three appliers the guest path uses — the trap facts replayed position-keyed, the opened
  lockables applied as `health = 0` plus a REMOTE death mark, and the building-health rows written
  with that same remote-death marking, so a death the saved world already rolled does not roll its
  drops a second time. Each applier counts what the live world took, so an entity the regenerated
  layer does not have (divergence) reaches the restore report instead of the log alone — and so does
  an entity that IS there and cannot carry the fact: the trap action library answers a tri-state
  verdict (`TrapActionOutcome`), and "this copy cannot represent the row" is a REFUSED row while "the
  local copy already carries the state" is not (`TrapActionVerdict`), because the second one's state
  really is in the world. Without the
  write, a host that restored a mid-run cut kept those facts in the kernel and shipped them to its
  guests while its own fresh world showed every trap untouched. A `layer-end` cut's rows describe
  the layer being replaced and are dropped before the audit begins, exactly like its world-item rows
  — and the archive does not carry them either (§3.4). The arm is released wherever the layer it
  belongs to can disappear: the replay's own refusal/throw paths, a new run
  (`WorldSaveService.TryBeginRun`), a `layer-end` restore, and the session ending
  (`WorldEntityKernelProjection`'s own subscription) — an arm that outlived its layer would make the
  next generation skip its layer-boundary reset and write a previous layer's facts into a new world.
- **Native run fields** keep their own seams, because they need different worlds. The two rarity
  multipliers (world-generation inputs) and the run clock base
  must be in place BEFORE `WorldGeneration.Start` derives the layer's time limit and trap budget,
  so the adapter writes them at the slot where the native `SaveSystem.TryLoadGame` used to run
  (`WorldGeneration.cs:252-262`, S3.4). The LAYER TIMER cannot use that slot — the game zeroes it
  while the generation finishes (`WorldGeneration.cs:3609`, §3.4) — so it lands at the first seam
  that follows the generation: the world-entry edge, or, for a member already in the world, the
  apply of the repair message itself (`TryWritePendingLayerTimer`). The recipe unlock table
  (`Recipes.recipes[].hasMadeBefore` /
  `.INT`) lands at the world-entry seam with the other native layer facts instead: the game REBUILDS
  the table in `WorldGeneration.Awake` and CUO's mod-content provider appends the custom recipes on a
  later Update frame, so a write at the save slot would see a table still missing every custom
  recipe and would refuse those rows. A snapshot that carries no native run-field row is restored
  with the live clock and recipe state, and the restore report names the gap; a recipe row whose
  index the world's finished table does not have is refused by name in the same report.
- **The local player's own character** is the one restored fact only the adapter can apply, and only
  once the scene has given it a body. Every stored key a present peer claims is bound into the
  character table its reconnect path sends from, but the key the LOCAL player claims comes back with
  the continue outcome and is queued on the local restore path — the same two-frame wipe a respawn
  uses (decision 170). That queue records WHICH RUN queued the snapshot, because the cancel rule has
  to tell the two apart: a restore this client's own run queued is dropped when this client instead
  follows a start it did not restore (and a run this client starts on its own drops whatever waited),
  while a restore a PEER handed over — the host sends a reconnecting player its character before the
  `WorldJoin` that starts its follow — belongs to exactly the follow being started and is never
  touched. Without the local apply, a continued host starts the layer with no character at all:
  `WorldGeneration.WorldPlacePlayer` hands out the starting supplies only on the run's first layer
  (`WorldGeneration.cs:1891-1919`), and the live 1 Hz character snapshot writes the character-table
  slot within a second, so the archive's copy would be gone before anything read it.
- **An item the file states no slot for is placed by the body's own rules.** A cut that lands inside
  a member's character-report window writes a kernel-held item into that member's file with slot `-1`
  (§3.4): the host knows the item exists and whose body holds it, not which slot the body had put it
  in. The local restore materializes that row and runs the same slot rules a handed-over item uses —
  the slot the row states when it has one (a `-1` row states none), then every other free slot, each
  write verified by reading the slot back — rather than guessing a slot in the archive. A body whose
  free slots all refuse it destroys the copy and names the item: the archive could not state a slot it
  never knew, and the kernel's row is the only carrier that still describes it.
- **The character's native fields** (`lastHappiness`, `caloriesConsumed`, `WoundView.cInfo`) land on
  the same local restore path, on its SECOND pass — after the body exists, after the wipe and after
  the items, which is the point the native load wrote them (`SaveSystem.cs:438-441`, decision 171).
  A value the native contract cannot hold is refused BY NAME rather than truncated or skipped: a
  happiness history that is not the game's whole ten-value window (the body's array is the game's own
  and its updater shifts that array in place), or a details array that is not the native four. A
  refused field keeps the live value, and every refusal reaches the restore report: a character whose
  snapshot carries none of the three is named as damage, and so is one whose fields are malformed —
  the report is the account, not the log alone. Only characters actually BOUND to a present peer are
  described: a stored file nobody claims restores nothing, and a damage line about it would describe
  a degradation the player never gets.

Verification boundary: the codec, the routing per row kind, the tables' caps and the replay
lifecycle are machine-verified in the Runtime suites; the parts that read the live game tables
(the keypad/geyser scans, the crack-sprite refresh) and the per-cell result of a replayed diff are
verified in-game — an adapter-level reflection host can read the real game list but cannot run
`GetBlock` (it calls a netstandard-2.1 API the test host lacks) or `Object.FindObjectsOfType`.

### 6.2 Version and build gating

- `protocolVersion` mismatch: the world is still opened in repair mode, with a loud warning that
  entities created by a newer protocol may not restore.
- `gameBuild` mismatch: repair mode with a warning.
- `contentFingerprint` mismatch: repair mode with a warning, the same rule as the two above — a content
  set that changed is a mod update, not a corrupted snapshot, so the world still opens. The per-entry
  salvage still decides the entries; what the fingerprint adds is the drift that salvage cannot see, a
  content set that changed while every stored content id still resolves. Either side reading the empty
  string ("unknown") is not compared.
- `schemaVersion` newer than the reader: the per-file/domain payload is skipped (unreadable file)
  rather than guessed; `schemaVersion` older than the reader needs an explicit reader-side
  mapping, never a silent assumption.
- Unknown JSON properties are preserved on rewrite when the writer has them, otherwise rejected
  explicitly — never silently dropped.

## 7. Backup policy

- Backups are written on: every save (the transaction in §5 always archives), layer transition,
  explicit player request, the configurable interval (`auto` kind), and before a restore replaces a
  live snapshot (the `pre-restore-backup` reason: the snapshot about to be replaced is archived under
  its own manifest, rewritten only in provenance, so the world's history holds a loadable copy of it
  in `backups/` rather than only in the `damaged-<stamp>/` folder).
- An interval cut is its own KIND, not a mid-run cut with a different reason: `WorldCutKind.Auto`
  names the archive (`auto-<stamp>.cuoz`) and rides the same seam, transient policy and report as
  every other trigger. The interval (default 10 minutes) restarts whenever a cut REACHES the writer —
  a committed cut of any trigger, or an attempt the writer refused — so a hand save, a layer boundary
  or a menu return does not buy an extra archive a minute later, and a world that cannot be written is
  retried once per interval rather than once per frame.
- The interval autosave is armed by the frame-end pump (`IWorldSaveControl.TryArmIntervalAutosave`)
  and only while a world is LOADED: a host that returned to the main menu still owns a world folder,
  and cutting it there would churn — and prune — the archive set of a world nobody is playing. A cut
  the player asked for always wins the seam; the interval never supersedes it.
- Retention keeps the newest N archives (default 10), never deletes the newest archive, and never
  lets a prune failure corrupt a world: the pass runs after every COMMITTED cut and after a promotion
  the player asked for (§6), deleting oldest-first, and a file it cannot delete is reported (warning +
  the cut's own account) while the cut stays committed and the world stays loadable.
- The interval, the retention count and the autosave switch are configuration, defaulting to an
  interval-based autosave the host can turn off. The surface is the BepInEx `ConfigFile` bridged to
  `IOptionsMonitor<SaveOptions>` (decision 25, `[Save]` section), read at each decision, so an edit
  hot-reloads without a restart; the bounds are clamped by the entry's range AND in `SaveOptions` —
  the entry clamp rewrites a file value before anything reads it, and the second clamp is the defence
  for a caller that builds the options directly.

## 8. Non-goals

- No cloud saves, no cross-machine save sharing, no anti-cheat on save contents, no host
  migration.
- No second archive format for backups — backups reuse this package format exactly.
- No wire-protocol change: this is a local disk/persistence surface.
- No coexistence with the native `save.sv` (decision 165).
