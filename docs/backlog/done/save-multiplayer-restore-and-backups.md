# S4 — Multiplayer restore, validation/recovery, scheduled backups

- Status: Done 2026-10-24 — all four stages are done and every row has a passing judgement. Row 2 (the
  cross-space claim) passed on `0.1.0+7b02e9d3`; row 3's fix is the done S4.3 ticket. Records:
  [recorded checks](#verification-by-build) (this close),
  (the earlier rows), and the stage tickets' own records.
- Acceptance (20261001-o, 20261001-p): rows 4–6 pass in batch `20261001-p`; rows 1–2 and 7 were judged in
  batch `20261001-o` with row 2 unproven at that run (no IP-direct session staged); row 3's fix was open in
  `done/save-new-player-starting-supplies.md`, now done; the 2026-10-24 batch closed row 2.
- Priority: High
- Category: Persistence / save system
- Scope: Stage 4 of `docs/backlog/done/save-system-mid-run-and-layer-end.md` includes configurable scheduled backups.
- Related: `docs/architecture/save-archive-format.md` §6/§7, `review/save-layer-end-save-and-restore.md` (S2), `done/save-mid-run-consistent-cut.md` (S3), `done/save-guest-restore-claim-and-legacy-store-retirement.md` (S4.1), `done/save-restore-account-surface.md` (S4.2), `done/save-new-player-starting-supplies.md` (S4.3), `done/systemic-save-backup-management.md` (owns the broader backup/restore product surface)

## Stage split

The stage is split into four deliverable-sized increments (AGENTS.md convention 11); each lands with
its own tests, gates, deploy-hash verification and independent adversarial review before the next
begins. This file stays the roadmap and holds no implementation work of its own.

| Stage | Ticket | Scope | State |
|---|---|---|---|
| S4.1 | `done/save-guest-restore-claim-and-legacy-store-retirement.md` | Scope 1's claim rules (transport-scoped, collision-safe) + scope 6 (retire the legacy `.bin` reconnect store) | done (rows 1–3 passed 2026-10-24) |
| S4.2 | `done/save-restore-account-surface.md` | Scope 2 + 3: the player-visible restore account (repair/recovery reporting of §6, the S4.1 claim refusals), and one account log line per save/restore with the per-domain record counts | done (row 2 passed 2026-10-24) |
| S4.3 | `done/save-new-player-starting-supplies.md` | A player the world has no character for joins as a NEW player: the run's configured starting supplies, granted once per body | done |
| S4.4 | `done/save-interval-autosave-and-backup-recovery.md` | Interval autosave, retention, the config surface, the failure-degradation matrix, and the decode-level refusal's backup-promotion recovery (acceptance row 6) | done |

## Design decisions frozen with the user

- 2026-09-14 — **New-player supplies (S4.3)**: any entry into a world where the world has no character
  for that player is supplied once with the run's `startingsupplies` setting, whether the player
  arrived through a restore or joined mid-run. The native grant is first-layer-only
  (`WorldGeneration.cs:1891`: `totalTraveled <= 0 && biomeOverride == None && debugStartDepth == 0`), so
  every later entry — and every restored world — otherwise gets nothing.
- 2026-09-14 — **Autosave default (S4.4)**: interval autosave on by default, every **10 minutes**,
  retention **10** archives (the format doc §7 already fixed "on by default, host-switchable, keep the
  newest 10").

## Scope

1. **Guest restore claim** — decision 162: identity is transport-scoped
   (`steam-<steamId64>` for Steam, `name-<sanitized display name>` for IP-direct). A guest
   present at the cut who joins the restored world claims their own character. A player absent
   from the package is a **new player**: fresh character and starting supplies, logged. A
   collision (same display name, different SteamID; or a Steam world opened over IP-direct) must
   never silently hand over another player's character.
   *S4.1 landed the claim rules; the "starting supplies" half is S4.3.*
2. **Recovery semantics** — the repair-mode reporting rules in the format doc §6 become
   player-visible: per-domain skipped counts, the affected content ids, the "fell back to backup
   X" message, and a one-time in-game report of what was lost. Deciding the surface for this is a
   user-visible design question; use an existing CUO surface (console output / notification) and
   ask before adding any new UI.
3. **Observability** — one log line per save/restore with world id, kind, cut phase, revision, and
   per-domain record counts, so a mismatch is diagnosable from the log alone (no
   "change code → deploy → reproduce → add logs" loop).
4. **Scheduled autosave and retention (configurable)** — interval autosave writing `auto-*.cuoz`
   (default 10 minutes, decided with the user), retention count N (default 10), a
   pre-restore backup (`pre-restore-backup` reason), and the config surface (BepInEx
   `ConfigFile` → `IOptionsMonitor`, per decision 25). Backup failure must never damage a world.
5. **Failure degradation** — disk full, read-only directory, pruning failure, concurrent host
   instances: each has a defined, logged, non-crashing behaviour.
6. **Retire the legacy character file** — `CasualtiesUnknownOnline.character-data.bin`
   (`Session/CharacterData/CharacterDataFileStore` + `CharacterDataFile`) was the pre-archive
   reconnect store: the host kept the last report per SteamID on disk so a reconnecting guest could
   be restored inside the same run. The world archive now holds one
   `characters/<playerKey>.json` per member PRESENT at the cut, per world — two persistent copies of
   the same facts, which is exactly the second source of truth decisions 162/164 set out to remove.
   The module is unreleased, so there is no migration burden: **deleted** in S4.1 (file, protobuf
   DTO, its composition-root parameter, its `PluginDeps`/deploy references and its tests), and the
   in-memory table (`CharacterDataStore`) is fed from the archive instead — a reconnecting guest is
   restored by the claim in Scope 1, not by a stale local cache.
   The 2026-09-10 decision allows breaking changes before the first release.

## Acceptance

| # | Scenario | Expected | Stage |
|---|---|---|---|
| 1 | Host + 2 guests save; both guests rejoin | Each claims their own character; no cross-claim; two sessions in a row stay stable | S4.1 |
| 2 | A Steam world opened over IP-direct | No silent cross-mode claim; the mismatch is reported and the player joins fresh | S4.1 (rule) + S4.2 (report) |
| 3 | A guest who was not in the package joins | Fresh character + starting supplies, logged | S4.3 (landed) |
| 4 | Interval autosave over several cycles | The expected number of backups, retention honoured, the newest never pruned | S4.4 (landed) |
| 5 | Disk full / read-only save directory | Loud failure, previous snapshot intact, session continues | S4.4 (landed) |
| 6 | Restore from a backup after a damaged live snapshot | Live snapshot preserved as evidence, backup promoted, action reported | S4.4 (landed) |
| 7 | A guest disconnects and rejoins a restored world, with no `character-data.bin` on disk | The character comes from the world archive's `characters/<playerKey>.json`; nothing else is written for it | S4.1 |

## The line-limit constraint (S4.4, resolved)

`WorldSaveService.cs` was at the 600 aggregate-line limit before S4.4's interval trigger and retention
policy joined it, so the cut-TRIGGER family moved out first (`WorldCutTrigger`: the armed request, the
bounded wait, the interval timer, the write and the retention pass) and the service kept WHETHER and
WHERE — the role, the world identity and the Continue entry. The same cycle split two more classes the
new work pushed over the limit, in each case along a responsibility the class already documented:
`WorldCatalog` (the worlds a root holds: listing, creation, rename, metadata, the `index.json` cache)
out of `WorldRepository` (one world's files), and `SaveSalvagePass` (§6's per-entry salvage) out of
`SaveArchiveReader` (opening a snapshot). No headroom was bought by shrinking comments or moving code
without a split.

## Verification limits
The multi-client rows (1–3) were machine-verified on 2026-10-24 (the IP-direct roster and the Steam-over-
IP-direct snapshot; [recorded checks](#verification-by-build)), so the earlier statement that they
needed the user's dual-client pass is retired. The look/feel of the player-visible surfaces remains the user's
judgement where a stage records it.

## Verification by build

- **2026-10-01, build `c3e2c6fcc`**. All three clients carried a distinctive marker item before the cut (`scrapmetal#host-item-554`, `climbingrope#third-client-item-3`, `waterbottle#guest-item-3`).
  - Unverified — A Steam world opened over IP-direct. Not staged: the run kept the Steam transport throughout (every `state` probe reads `transport: Steam`). On rejoining the restored world the client read `CUO new player: starting supplies (light) given — emergencylight.` and its tree held one freshly created `emergencylight#guest-item-5`. The batch plan assigns these rows to Run C (the backup/recovery world); they were not executed here. The third client was quit and cold-relaunched twice. After both rejoins its tree held the character the restore had bound, unchanged (`rosepod#guest-item-6` + `emergencylight#guest-item-5`), and its log shows `Received character restore (3 items)`.
- **2026-10-01, build `f4ddfcf11`**. Checks included `WorldSaveDegradationTests`, `WorldSaveRecoveryTests`. Cases — 3 passed. With the interval set to one minute through the config-entry path: cuts at 12:22:15 (manual), 12:25:07 (auto, immediately due), 12:26:07 (auto), 12:26:35 (manual), 12:27:35 (auto after the restart); every account after the third reads `3 archive(s) kept, 1 pruned` and the newest archive is present in each listing. Live read-only: deny-write on the world folder → `cut refused … StageFailed (.staging is denied)`, `live/manifest.json` hash unchanged, no new archive, the client kept playing, and the next cut after the ACL was removed committed; the suite's `WorldSaveDegradationTests` injects the disk-full half. **Limit:** disk full itself was not produced live — see this batch's S4.4. `live/run.json` corrupted → Continue: `the snapshot has no readable run baseline (run.json)`.
- **2026-10-24, build `7b02e9d3`**. The final direct-IP claim checks completed the restore sequence. Rows 4 to 6 relied on earlier checks of the same behavior and were not repeated in this review.
