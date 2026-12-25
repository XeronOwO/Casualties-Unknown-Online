# CUO Backlog

## Workflow
- Use one ticket per file. Repeat the folder status in the ticket. Keep decisions, dates, expected results, evidence and remaining work together. Active work needs a `## Run sheet` with checkboxes. Finish it before closure.
- Each index row links the file, repeats the first priority token when present and names the work in one clause. `BacklogIntegrityGateTests` checks placement, priority, coverage and length.
- **Mandatory before commit or push.** Write all tickets and index entries in idiomatic English, including examples, updates and closed records. Preserve the full intent, scope, constraints, optional choices and corrections. Describe localized output by meaning or resource key. Check the diff, linked evidence and commit message. Block delivery of conversations, literal translations of private remarks, personal context or identifying data. Use roles in place of names. In log excerpts and capture names, labels such as `guest-item-5` retain the issuing role and counter without the account number. Check these details by hand even when the language tests pass. Rewriting shared history requires explicit approval for the specific change.
- Examples illustrate a request. Preserve the requested entry point and user action through design, implementation and acceptance. Enumerate applicable cases from their owning source. Before closing a ticket or batch, compare every requested outcome with actual behavior across roles, states and entry points. Record the comparison and keep omissions open unless the owner changes scope. Refusals, inventories and passing examples alone cannot establish full implementation.
- Choose checks by impact under the [working agreement](../../AGENTS.md) and [live acceptance](../acceptance/AGENTS.md). Compatible cases can share a session. Move accepted work to `done/`, rejected work to `todo/` with `- Status: Todo — Rejected (…)`, and missing dependencies to `review/` with the blocker. Keep pending checks open. Keep implementation gaps distinct from missing evidence.
- Record each result once under [the evidence rules](../acceptance/workflow.md#7-recording-results). Keep repeat steps and limits with the verdict.
## Status folders
| Folder | Meaning |
|---|---|
| `todo/` | Open work, not started |
| `in-progress/` | Active development in progress |
| `review/` | Awaiting verification or its prerequisites |
| `done/` | Landed / closed |
| `future/` | Deferred, low priority, or future architecture work |
| `resolved/` | Decisions resolved without further code action |
| `watchlist/` | Maintainability / architecture watch items |

See [review-block triage](../development/review-triage.md) for open verification dependencies.
## Ticket index
### In progress
- [Portable verification](in-progress/portable-verification-evidence.md) — **High** — consolidate evidence and retire disposable output.
### Review
### Todo
### Future
- [Personal consent](future/1.0-cross-player-item-use-has-no-consent.md) — **Low** — recipient preferences for feeding.
- [PVP](future/pvp.md) — **Low** — deferred until PvE is stable.
- [Optional multiplayer features](future/krokmp-candidates.md) — **Low** — voice and vote-kick.
- [Together compatibility](future/krokmp-compatibility-adapter.md) — **Low** — compatibility adapter for Together.
- [Adapter-shell verification harness](future/adapter-shell-verification-harness.md) — **Low** — keeps the live-game half.

### Resolved

- [The end-of-layer choice must reach every member](resolved/layer-complete-choice-for-members.md) — **High** — the 2026-10-24 ruling: only the host presses.
- [A dropped enemy attack is never re-issued](resolved/enemy-attack-delivery-recovery.md) — superseded: the victim judges its own hit.
- [IP-direct duplicate names allowed](resolved/ip-direct-duplicate-names.md) — an accepted IP-direct property.
- [check-architecture.ps1 performance](resolved/check-architecture-performance.md) — **Medium** — the script became C# gate tests.
- [Runtime log errors (2026-08-30)](resolved/runtime-log-errors-2026-08-30.md) — HotRepl, not CUO.
- [Sleep behavior policy](resolved/sleep-behavior-policy.md) — sleep stays allowed; no new gate.
- [Command authorization gateway](resolved/command-authorization-gateway.md) — absorbed into the Application-layer ticket.
- [Kernel replication namespace move](resolved/kernel-replication-namespace-relocation.md) — absorbed into the Application-layer ticket.
- [Runtime DI feature lifecycle](resolved/runtime-di-feature-registration-lifecycle.md) — rewritten as the composition-root ticket.
- [Remote backpack parity](resolved/remote-backpack-native-interaction-parity.md) — **Critical** — absorbed: its routing table is deleted.
- [Remote backpack item projection](resolved/remote-backpack-item-projection-acceptance-issues.md) — **High** — absorbed by the native-intent rework.
- [The item identity bridge](resolved/item-identity-bridge.md) — **Low** — resolved without code: the index already runs both ways.
- [Bilingual human documentation](resolved/bilingual-human-docs.md) — **Medium** — absorbed by the two-block `en/` + `zh/` standard.

### Done
- [World colour filters](done/world-colour-filters.md) — **Medium** — Local, luminance-preserving scene colours.
- [Nearby MP3 playback](done/player-music-sync-playback.md) — **Medium** — Ordinary Play starts nearby listeners together.
- [Built-in content IDs](done/namespaced-content-identifiers.md) - **Medium** - Use `casualties_unknown` for items, blocks and the player selector.
- [Motion and fluid cadence](done/direct-cadence.md) - **Medium** - Schedule each recipient independently and measure delivery under load.
- [Passive notices over native panels](done/hud-notices-over-native-panels.md) - **Medium** - Keep game tasks readable.
- [Recipe availability](done/crafting-availability-frames.md) - **Low** - Default-on green and red recipe frames.
- [Oversized Online UI views](done/online-ui-view-classes-exceed-line-budget.md) - **Medium** - Share row layout across panel and window views.
- [World commands](done/world-commands.md) - **Medium** - Block coordinates, cursor completion, debug display and editing.
- [World markers and quick pickup](done/direct-gestures.md) - **Medium** - Readable pings and mutually exclusive input.
- [Encounter and sound fidelity](done/direct-encounters.md) - **High** - Corpse destruction and positional cues.
- [Individual mercenary ending and spectator rejoin](done/individual-mercenary-ending.md) - **High** - Per-player endings with one shared story barrier.
- [Character choice and story progression](done/direct-journey.md) - **Critical** - Start, spawn, dialogue and separate endings.
- [Body ownership and recovery](done/direct-body.md) - **Critical** - Local physics, remote pose and held items.
- [IP identity and grants](done/direct-identity.md) - **Critical** - Persistent proof and transport parity.
- [Carried-item custody transitions](done/direct-custody.md) - **High** - Match rows to the active character.
- [One command channel](done/direct-commands.md) - **High** - Native access, verbs and completion.
- [Mod author experience expansion](done/mod-author-experience-expansion-goal.md) — **High** — UI, persistence contracts and author guides.
- [Player recovery and waking](done/player-stamina-recovery-and-sleep-wake.md) - **Medium** - Synchronized recovery rate and voluntary wake controls.
- [Player page is informational](done/player-page-information-only.md) - **Critical** - Remove gameplay actions and keep player controls contextual.
- [Online UI ergonomics](done/online-ui-ergonomics.md) — **High** — native dropdowns, scrollbars, fixed frame and right-aligned controls.
- [Bilingual Mod author documentation](done/bilingual-mod-author-documentation.md) — **High** — complete author guidance in Chinese and English.
- [Mod API foundation](done/mod-api-foundation.md) — **High** — host-owned world and stable item persistence with documented capability boundaries.
- [Private playtest package](done/private-playtest-restore.md) — **High** — verify two full packages, ninth-layer restore and a friends-only Steam session.
- [Retail difficulty options](done/retail-difficulty-options.md) — **Medium** — add seven optional challenges to native run settings with Desolate defaults.
- [Retail multiplayer audit](done/retail-multiplayer-audit.md) — **High** — 106-case retail parity and session audit.
- [Mod developer tools](done/phase5-tooling-ecosystem.md) **Medium**. Build and test a mod independently of Unity.
- [Prediction and reconciliation](done/generic-prediction-runtime.md) **Medium**. Settle exact operations and preserve newer local input.
- [Member report validation](done/strict-validation-anti-cheat.md) **Medium**. Check the current generation and container ownership.
- [Filled containers as ingredients](done/filled-container-ingredients.md) **Medium**. Select empty vessels for destructive recipe lines.
- [Enemy decisions](done/enemy-combat-order-policy-kernel.md) **Medium**. Deterministic host targeting and item contact.
- [Layer generation and arrival](done/layer-generation-and-arrival.md) **High**. Shared placement, modifiers, late arrival and host floor choices.
- [Private chat](done/private-chat.md) **Medium**. Only the sender and the named recipient see the line.
- [Battery charger slots](done/battery-charger-slots.md) **High**. The host binds each battery and awards the first gift once.
- [Scrap eater payment](done/scrap-eater-payment.md) **High**. Each contribution consumes the exact item and advances the shared machine.
- [Remote inventory actions](done/remote-inventory-actions.md) **High**. Pour, combine, transfer and trade across two inventories.
- [Loaded flesh rebuilder treats teammates](done/1.0-remote-loaded-flesh-rebuilder.md) — **High** — exact load pays for head treatment.
- [Remote organic amputation follows retail limb rules](done/1.0-remote-organic-amputation-native-parity.md) — **High** — healthy cuts and prosthesis fitting.
- [Stock buildings diverge after descent](done/1.0-stock-buildings-diverge-after-descent.md) — **High** — peers get different layouts.
- [Ceiling turret shots disagree on shared damage](done/1.0-ceiling-turret-world-damage.md) — **High** — shared gun damage.
- [Split the character-data and item authority services](done/1.0-split-character-data-and-item-authority.md) — **Medium** — split restore and reports.
- [A moved building can miss shared damage](done/1.0-moving-building-damage.md) — **High** — damage follows the building's identity.
- [Laser drone shots disagree on shared damage](done/1.0-laser-drone-damage-diverges.md) — **High** — shared beam damage follows the host.
- [The same player must keep one identity across transports](done/1.0-transport-handover-identity.md) — **High** — a transport switch keeps one character.
- [A broken fan blade can generate scrap twice](done/1.0-fan-blade-break-is-local.md) — **High** — one blade creates one shared scrap.
- [A fan's world damage depends on which client sees it](done/1.0-fan-world-damage-is-decided-twice.md) — **High** — the host owns world hits.

- [A guest's fan blade can destroy a shared world item](done/1.0-fan-repeats-world-item-damage.md) — **High** — the host owns ground-loot hits.

- [The host occasionally stalls at the lab entrance](done/1.0-lab-entrance-movement-stalls.md) — **High** — walking resumes after arrival.

- [A lab guard door spends its spawn twice](done/1.0-lab-guard-door-spawns-twice.md) — **High** — one shared charge spawns one guard.

- [Remote prosthetic repair](done/1.0-remote-prosthetic-repair.md) — **High** — the repair runs with the operator and spends their material.

- [Rebuild rows from the game](done/1.0-rebuild-each-acceptance-row-from-the-game.md) — **High** — from the game, one row at a time.

- [One acceptance run covers every case](done/1.0-one-acceptance-run-covers-every-case.md) — **High** — measure core and milestone coverage.

- [The batch compares the two clients' live world](done/1.0-the-batch-compares-live-world-state.md) — **High** — native terrain parity inside a batch.

- [Run change ordering](done/1.0-the-run-change-arrives-after-its-batches.md) — **High** — guests adopt the epoch before its first batch.

- [A relayed break retains native sound](done/1.0-a-relayed-break-never-presents.md) — **High** — adjacent breaks each present on the receiver.

- [Generated geyser placements survive Continue](done/1.0-the-restore-cancels-its-own-wait.md) — **High** — the saved stock layout is reconciled.

- [Guest opening kit](done/1.0-the-guests-body-outlives-its-world.md) — **High** — the fresh run grants all four supplies.
- [Run lifecycle and world projection](done/1.0-run-lifecycle-and-world-projection.md) — **Medium** — separate owners for layer reset and entry.

- [Rejoined member's item identity](done/1.0-the-rejoined-member-keeps-its-own-id-for-a-seated-item.md) — **High** — the saved ID survives two entries.

- [Heal and item placement](done/1.0-the-heals-value-does-not-stay-on-the-body.md) — **High** — both bodies recovered in the full batch.

- [Restored clone markers](done/1.0-the-hosts-clone-misses-a-marker.md) — **Medium** — the host renders both members' markers after Continue.

- [Long-run save cuts](done/1.0-the-save-cut-that-never-commits.md) — **High** — command and menu cuts committed in the milestone.

- [Bandage wrap press](done/1.0-the-bandage-holding-never-stamps-on-the-press-frame.md) — **High** — waits for the native minigame before pressing.

- [Split the code audit ledger](done/1.0-split-the-code-audit-ledger.md) — **Low** — six area ledgers reached from one index.

- [Give guest batch replay its own owner](done/1.0-split-the-kernel-protocol-service.md) — **Low** — guest revision ordering and range repair.

- [The run's preset never reaches the start](done/1.0-the-runs-preset-never-reaches-the-start.md) — **High** — the world starts chipped.

- [The runtime entities outlive the world](done/1.0-the-runtime-entities-outlive-the-world.md) — **High** — the leave drops the runtime creations.
- [Give refused for a distance](done/1.0-a-give-refused-for-a-distance-the-member-never-had.md) — **High** — the world hand-over reaches the member's bag.
- [The game window never takes the front](done/1.0-the-game-window-never-takes-the-front.md) — **High** — zero foreground in both watches.
- [Physics steps crawl in a slice](done/1.0-the-physics-steps-crawl-inside-a-slice.md) — **High** — the drive crossed the wrap's finish window.
- [The bandage hand never holds](done/1.0-the-bandage-hand-never-holds-the-wrap.md) — **High** — pressed on the window; green alone and in a slice.
- [The restore drops what the member carried](done/1.0-the-restore-drops-what-the-member-carried.md) — **High** — the cut waits on the kernel's rows.
- [The journal repair re-sends history forever](done/1.0-the-journal-repair-resends-forever.md) — **High** — a second ask for the same start sends a checkpoint.
- [Acceptance failure paths and replay](done/1.0-acceptance-failure-paths-and-update-replay.md) — **High** — 39/39; every failure row red on demand.
- [Acceptance rows as C# cases](done/1.0-acceptance-rows-as-c-sharp-cases.md) — **High** — 39/39 in 276.1 s; the two clients' logs are read together.
- [Same names must not merge characters](done/1.0-ip-direct-duplicate-names-mix-characters.md) — **High** — the key follows the client, not the name.
- [Push and carry have no host switch](done/1.0-rule-toggles-missing-for-carry-and-push.md) — **Low** — two landed; the stack limit was dropped by decision.
- [Adapter capability catalog](done/adapter-capability-catalog.md) — **High** — a Required failure refuses; an Optional unit can be switched off.
- [1.0 regression: the verified rows on the release build](done/1.0-regression-sweep.md) — **High** — every batch carried or named.
- [An acceptance suite: one command, cases, a report](done/1.0-acceptance-suite.md) — **High** — one command, every case, a report; 39 rows at 288.7 s.
- [The give's container backpack clip](done/1.0-give-container-sound-unread.md) — **Low** — the receiver now hears the load.
- [A restored character's item is not judged](done/1.0-restored-character-item-is-not-judged.md) — **High** — the set is stated after the restore.
- [A minigame's click-start edge never arms](done/1.0-minigame-click-edge-never-arms.md) — **High** — a held key has one edge; taps pass the row.
- [Split SessionService at its seams](done/split-session-service.md) — **Medium** — 599 → 579; one owner for the peer order.
- [Acceptance declarations never register](done/1.0-acceptance-declarations-not-registered.md) — **High** — the probe now finds a nested type.
- [Split the world message services at their seams](done/split-world-service-messages.md) — **Medium** — 613 → 450; both debt entries gone.
- [Split the block-break apply path out](done/split-block-break-remote-apply.md) — **Medium** — 688 → 403 lines; both directions of the break cross.
- [A continue refuses a healthy row for a building that is gone](done/1.0-cut-outlives-a-felled-building.md) — **High** — accepted when the area exists.
- [Split the save archive reader at its seams](done/split-save-archive-reader.md) — **Medium** — 619 → 421 lines; the restore re-read on the real game.
- [Nobody counts a player's deaths](done/1.0-player-death-stats-missing.md) — **Low** — `/deaths` reads 2 on both clients after a continue.
- [Host cannot host after a continue](done/host-cannot-host-after-continue.md) — **High** — continue, then host: the member joins the same run.
- [The acceptance suite finishes under five minutes](done/1.0-acceptance-under-five-minutes.md) — **High** — 39/39 in 299.8 s, the trap blast included.
- [A save after trap damage keeps every row](done/1.0-save-after-building-damage-loses-entity.md) — **High** — 2 applied, 0 refused after a blast.
- [A continued world loses a geyser row](done/1.0-continue-loses-a-geyser-row.md) — **High** — 117/117 applied, one-to-one match.
- [A continued world loses the geyser types](done/1.0-continue-loses-geyser-types.md) — **High** — 104/104 applied, 0 refused.
- [A followed continue keeps no character](done/1.0-followed-continue-keeps-no-character.md) — **High** — the character arrives with the invite.
- [A world's live save is one archive](done/1.0-save-live-snapshot-single-file.md) — **High** — one `live.cuoz`, no loose JSON; legacy Continue, 38/38 green.
- [The block tables differ](done/1.0-block-table-diverges-between-clients.md) — **High** — entry and post-break totals agree.
- [A live member's block table can drift](done/1.0-live-block-table-never-resyncs.md) — **High** — 60 s fallback read on the member.
- [The item colour survives save/continue](done/1.0-item-colour-does-not-survive-continue.md) — **High** — both players' colours come back after the reconnect.
- [A session ignores the solo character unlocks](done/1.0-multiplayer-character-choice-ignores-solo-unlocks.md) — **High** — any pick; solo unchanged.
- [Late-layer mechanism switches need one answer](done/1.0-late-layer-mechanism-switches-need-sync.md) — **High** — both clients attack after the cutscene.
- [A destroyed body keeps its facial updating](done/1.0-a-destroyed-body-keeps-updating-its-facial.md) — **High** — clone dropped with the body.
- [A guest holds a role without a world](done/1.0-guest-joins-with-a-role-and-no-world.md) — **High** — run-end scope clears the stale join.
- [1.0: `/heal @a` leaves the member unchanged](done/1.0-console-heal-does-not-restore-a-member.md) — **High** — restore read on the member.
- [A trigger event waits for the whole living team](done/1.0-trigger-events-wait-for-the-whole-team.md) — **Medium** — the pod names the missing; no passengers.
- [A host leaving the world strands the members](done/1.0-a-host-leaving-the-world-strands-the-members.md) — **High** — relay pulls them out.
- [The pinyin search follows the game language](done/1.0-pinyin-search-finds-no-chinese-name.md) — **Medium** — zh-CN matches; English is a documented limit.
- [The crafting screen opens again](done/1.0-crafting-screen-throws-on-a-recipe-sprite.md) — **High** — our recipe had no prefab; a placeholder holds.
- [The member waits for a host that waits for it](done/1.0-member-waits-for-a-host-that-waits-for-it.md) — **High** — the heartbeat holds the join open.
- [A guest keeps its role after the session ends](done/1.0-a-guest-keeps-its-role-after-the-session-ends.md) — **High** — the role clears; a session joins.
- [A member's removal throws in the renderer](done/1.0-member-removal-throws-in-the-renderer.md) — **High** — read at a leave.
- [Adapt the mod to the game's 1.0 release](done/adapt-to-1.0.md) — **Highest** — the release build is read end to end; the rest is user decisions.
- [A trader's copy is created by its own prefab id](done/1.0-enemy-roster-adopts-unresolved-rows.md) — **High** — the roster adopts aligned with 0 unresolved.
- [1.0: remote limb operations carry no limb](done/1.0-remote-limb-operations-carry-no-limb.md) — the dose lands on the patient, read on both clients.
- [1.0: the IP-direct guest drops out](done/1.0-ip-direct-guest-disconnects.md) — **High** — a stale box build, synced by the suite.
- [The overlay's buttons are silent](done/overlay-buttons-are-silent.md) — **Medium** — every control plays the game's own click.
- [1.0: a capability installs and comes off as a unit](done/1.0-capability-install-units.md) — **High** — an optional capability turned off is gone.
- [IP direct shows the purchase notice when Steam is not ready](done/ip-direct-shows-the-purchase-notice.md) — **High** — IP runs ask first.

- [1.0: a customized item reaches the other clients](done/1.0-item-customization-truth.md) — **Highest** — the display shows the owner's label and colour.
- [1.0: layers beyond the fifth need no adapter change](done/1.0-layers-beyond-the-fifth.md) — **Medium** — the depth is data; nothing caps it.
- [1.0: dune mode needs no sync](done/1.0-dune-mode.md) — **Low** — presentation-only, read from the release code.
- [1.0: the final layer's ending is the host's state](done/1.0-endings-authority.md) — **High** — the ending is the host's, in the run row and the save.
- [A guest can start the wrong ending](done/1.0-the-guest-can-start-the-wrong-ending.md) — **High** — shared surface choice, playback and descent.
- [A cargo pod advances a guest's world alone](done/1.0-cargo-pod-advances-a-guest-alone.md) — **High** — the host arbitrates cargo pod use.
- [1.0: a prosthetic limb reaches the other clients](done/1.0-prosthetics.md) — **High** — the clone carries the peg limb.
- [The wire carries a prosthetic](done/1.0-the-wire-carries-no-prosthetic.md) — **High** — the member's clone shows the owner's peg.
- [The continued run's dropped rows](done/1.0-the-continued-run-meets-reports-for-items-it-never-carried.md) — **High** — a destroy is judged.
- [1.0: the release's run settings reach the baseline and the save](done/1.0-run-settings-extended.md) — **High** — 50 keys ride the run row.

- [Save backups are too many and disorganized](done/save-backups-overwhelm-the-archive.md) — **High** — deletes, an editable ceiling, runs not folders.
- [Console input keys break Minecraft's rules](done/console-input-keys-violate-the-minecraft-rules.md) — **Medium** — empty Enter closes; up walks history.
- [The native console is an unpoliced authority hole](done/native-console-is-unpoliced.md) — **High** — refuses the report and pushes the host's record back.
- [The trap layout never carries a crystal row](done/trap-layout-crystal-rows-empty.md) — **Low-Medium** — the crystal row read on a live crystal.
- [A continue refuses and loses world-entity rows](done/world-entity-restore-refuses-every-row.md) — **Medium** — destroyed facts satisfied.
- [Launcher fails only for real reasons](done/launcher-fails-when-the-alt-box-cannot-start.md) — **Low** — every row read.
- [Cross-player use by drag shows nothing](done/cross-player-drag-use-feedback.md) — **Medium** — every row read: the cue names the target and hides on release.
- [Save system: layer-end and mid-run saves](done/save-system-mid-run-and-layer-end.md) — **High** — every criterion carried by a reading.
- [Plugin as a host shell](done/plugin-host-shell.md) — **Medium** — the overlay's layout is read: fits, no clipping, every control named.
- [Remote clone trails a nap transition](done/remote-clone-trails-the-nap-transition.md) — **Medium** — a far jump lands the replica; fixed and read.
- [Unified remote display projection](done/unified-remote-display-projection-rework.md) — **High** — the clone stands and poses where the member does.
- [Pinyin search as a standalone mod](done/pinyin-search-standalone-mod.md) — **Medium** — the native search box typed with pinyin, read on the live client.
- [Recursive crafting as a standalone mod](done/recursive-crafting-mod.md) — **Low-Medium** — resolver, panel third state, merge and the look read.
- [Native run field parity](done/save-native-run-field-parity.md) — **Medium-High** — all three rows read: the multipliers, the crafting flag, the named field.
- [S3 — Mid-run consistent cut and world diff](done/save-mid-run-consistent-cut.md) — **High** — every in-game row is machine-read.

- [Drag-use aims at the model, not a fixed circle](done/cross-player-drag-use-model-bounds.md) — **Medium** — the pointer opens the teammate it is on.
- [A guest keeps a dead lobby](done/a-guest-keeps-a-dead-lobby.md) — **High** — the guest leaves the dead lobby and joins the next one.
- [S2 — Layer-end save and restore](done/save-layer-end-save-and-restore.md) — **High** — six rows read; Continue stays lit without the native save.
- [Restore drops unclaimed characters' carried rows](done/restore-leaves-stale-carried-rows.md) — **Medium** — no rows for a character the session never bound.
- [S3.4b — Native character fields](done/save-native-character-field-parity.md) — **Medium-High** — the three displays read back after a continue.
- [Handshake identity and refusal reasons](done/handshake-identity-and-refusal-report.md) — **Medium** — a refusal names the dimension in the guest's own words.
- [The wire surface is recorded beside the protocol version](done/wire-surface-baseline.md) — **Medium** — the surface is recorded; the gate arms at release.

- [The command console is a contract](done/the-command-console-is-a-contract.md) — **High** — one key, two languages; row 13 read.
- [Cross-player semantics from the game's own data](done/mod-cross-player-native-semantics.md) — **High** — the cross rows are measured.
- [Display proxy reports itself as a spawn](done/display-proxy-reported-its-own-spawn.md) — **High** — the storm's loop is gone.
- [Give creates liquid containers](done/give-creates-empty-liquid-containers.md) — **Medium** — a given container arrives full.
- [Late joiner stuck at loading](done/joining-a-running-world-sticks-at-the-loading-screen.md) — **High** — the release now reaches a late joiner.
- [Remote medical — Stage 1: injection](done/remote-medical-stage-1-injection-session.md) — **High** — every row read; a stale handshake is rejected.
- [Remote medical parity — roadmap](done/remote-medical-native-minigame-parity.md) — **High** — native surfaces implemented or recorded.
- [Guest remote pose/head desync](done/guest-remote-pose-head-orientation-desync.md) — **Medium** — carried all along; the look and facing match.
- [Remote medical — Stage 2: shrapnel](done/remote-medical-stage-2-shrapnel-multiplayer.md) — **High** — every row read; each operator drains only its own pair.
- [A cross-player eat runs the game's own steps](done/cross-player-eat-skips-native-steps.md) — **High** — the replacement lands in the owner's slot.
- [The pre-run lobby can deadlock](done/the-pre-run-lobby-can-deadlock.md) — **High** — rows 1-2 read; a dropped member is released at the 30 s bound.
- [Make the round boundary mechanical](done/make-the-round-boundary-mechanical.md) — **Medium** — records expire per round; the step rules fit 3 KB.
- [Split the body-verb service](done/split-the-body-verb-service.md) — **Medium** — 619 lines became 407 + 181 + 150; four rows judged.
- [Move the acceptance input channel out](done/move-acceptance-input-out-of-the-build.md) — **Medium-High** — the type split; one install report.
- [Use on a sleeping target](done/use-on-sleeping-target-refused.md) — **Medium** — judged; treatment lands without waking.
- [Damage callers that skip the report](done/unhooked-damage-block-callers.md) — **Low-Medium** — judged; partial damage converges.
- [Trade domain dual-side runtime](done/trade-domain-dual-side-runtime.md) — **High** — judged; the revive's snapshot carries it.
- [Sounds whose native call is suppressed](done/suppressed-native-call-sounds-stay-unheard.md) — **Low** — judged; the peer now plays the native gore.
- [The opener can claim a key the game is rebinding](done/enter-opener-keybind-capture.md) — **Low-Medium** — judged by staged keys.
- [Entity hit flash on the peer](done/host-entity-hit-red-flash-not-visible-on-guest.md) — **Medium** — closed; replayed 5× for 8 swings.
- [A give degrades to a ground drop](done/give-degrades-to-a-ground-drop-and-rearranging-retires-it.md) — **Critical** — closed.
- [Dead suffix on the member menu](done/dead-player-right-click-name-suffix.md) — **Medium** — closed; the marker never pays for the name.
- [A member dropped by a third client](done/guest-entity-dropped-by-third-client.md) — **High** — closed; both halves read.
- [Markerless runtime binds](done/runtime-entity-markerless-bind-absorption.md) — **Low-Medium** — closed; row 9 read on both clients.
- [Item and body sound families](done/unhooked-item-and-body-sound-families.md) — **Low-Medium** — closed; row 2 became decision 271.
- [The trader kept talking beside a corpse](done/trader-mutters-forever-near-a-corpse.md) — **Medium** — fixed; 329 in 5s -> 2 in 12s.
- [State streams flooded the wire](done/item-move-stream-floods-the-wire.md) — **High** — closed; 213 -> 20 KB/s.
- [Concurrent medical operations](done/concurrent-medical-operations.md) — **Medium-High** — closed; every matrix row read, including no-duplicated-progress.
- [Remote medical: the stage-3 actions](done/remote-medical-stage-3-other-actions.md) — **High** — closed; all eight matrix rows read.
- [Dead member stranded by a host descent](done/dead-member-stranded-by-a-host-descent.md) — **High** — three causes fixed; verified end to end.
- [`/kill` — the game's own kill verb](done/kill-command.md) — **High** — all six rows read on the deployed build.
- [Remote medical panel speech text desync](done/remote-medical-panel-speech-text-desync.md) — **High** — every row read.
- [Pain vocalizations and bark](done/sync-player-pain-vocalizations-and-bark.md) — **Medium** — rows 1-3 read: the peer plays gore2 361 times.
- [Lockpick pain "reaches no peer"](done/lockpick-pain-reaches-no-peer.md) — **High** — not a defect; the reading was a deduped names diff.
- [Bark reaches no peer](done/bark-vocalization-reaches-no-peer.md) — **High** — the relay resolved the clip by resource path; fixed and read back.
- [Nested container clone proxy leaks](done/nested-container-clone-proxy-leaks-as-world-item.md) — **Medium** — defensive branch; the shape cannot be produced.
- [Topical limb action shape](done/topical-limb-action-shape.md) — **Medium** — the classifier decides by the limb action; unfitting containers refuse by name.
- [Guest background ghost item sounds](done/guest-background-ghost-item-ground-sounds.md) — **Medium** — ghost impacts suppressed by role.
- [Remote medical treatment operations](done/remote-medical-treatment-operations.md) — **Medium** — the limb drag commits through the host-arbitrated operation.
- [Escape closing the console also opens the pause menu](done/escape-closing-the-console-also-opens-the-pause-menu.md) — **Low** — one press, one surface.

- [Enter on an empty console does not close it](done/console-enter-on-empty-does-not-close.md) — **Low** — four rows judged.

- [A limb component applied outside a world throws every frame](done/a-limb-component-applied-outside-a-world-throws-every-frame.md) — **Critical** — fixed

- [No compatibility branches before the first release](done/no-compatibility-branches-before-the-first-release.md) — **High** — gate proven, rows read.

- [Completion is not a command system yet](done/completion-list-keys-and-ids-disagree.md) — **High** — five defects, one list, eight rows.

- [A disconnected member leaves his arrow on the HUD](done/a-disconnected-member-leaves-his-arrow-on-the-hud.md) — **Medium** — leaves and returns.

- [Selectors exclude the executor](done/selectors-exclude-the-executor.md) — **Medium** — every row judged, including the solo case.

- [The host rolls a second drop set](done/host-blast-rolls-a-second-drop-set.md) — **Medium** — one set, both clients.

- [The oversized classes](done/split-the-oversized-classes.md) — **High** — twenty splits, queue empty, debt file empty.

- [The player context menu's name is not drawn](done/context-menu-name-wraps-behind-actions.md) — **Medium** — user-confirmed, rows settled.

- [Item custody: one authority and one local projection](done/item-custody-single-authority.md) — **Critical** — all five rows pass.

- [The satellite mods failed to load](done/music-and-recursive-crafting-mods-fail-to-load.md) — **High** — three rows judged.
- [Player-facing text is localized per receiver](done/player-facing-text-localized-per-receiver.md) — **High** — every row judged 2026-11-01.

- [A command owns its usage line](done/a-command-owns-its-usage-line.md) — **Medium** — five rows judged, closed by the review sweep.

- [The console caret lines up with the text](done/console-caret-misaligned-with-text.md) — **Medium** — done.

- [A world item is rendered by a display object](done/a-world-item-is-rendered-by-a-display-object.md) — **High** — done.

- [The context menu does not block the pointer](done/context-menu-does-not-block-the-pointer.md) — **High** — done.

- [The hand-staged pointer gives way to the virtual pointer](done/the-acceptance-channel-replaces-its-staged-pointer.md) — **High** — done.

- [A drag out of a backpack drops the item](done/use-drag-out-of-a-backpack-drops-the-item.md) — **Critical** — done.

- [The console's completion shows nothing while a command is typed](done/console-completion-shows-no-suggestions.md) — **High** — done.

- [Closing a teammate's backpack teleports the ring before it shrinks](done/closing-a-teammates-backpack-teleports-the-ring.md) — **Medium-High** — done.

- [New recipe files are rejected by the evaluator](done/new-recipe-files-are-rejected-by-the-evaluator.md) — **High** — done.

- [A give from the ground swallows the item](done/give-from-the-ground-swallows-the-item.md) — **High** — fixed.

- [A dragged display proxy vanishes out of an opened remote backpack](done/drop-out-of-a-remote-backpack-keeps-the-item.md) — **High** — fixed.

- [A dropped container arrives empty on the other side](done/a-dropped-container-arrives-empty-on-the-other-side.md) — **High** — judged.

- [A zero player id rendered as a player named player-0](done/a-zero-player-id-rendered-as-a-name.md) — **High** — fixed, judged.

- [Right-clicking an item also opens the member menu](done/right-click-on-an-item-also-opens-the-menu.md) — **High** — judged.

- [Giving an item into another player's backpack is not the native transfer](done/give-into-backpack-plays-no-sound.md) — **High** — closed: click only.
- [Merge the remote-inventory design into the corpus](done/merge-remote-inventory-design-into-corpus.md) — **Medium** — the rules live in the corpus
- [The run coordinator is over the class-size line](done/run-coordinator-over-the-class-line.md) — **Medium** — the size exemption was already on record.
- [Entity drop loses fresh state on the guest](done/entity-destruction-drop-guest-fresh-state-loss.md) — **Medium** — read.
- [Pinyin search for CUO](done/pinyin-search-mod.md) — **Medium** — closed as superseded; the standalone mod holds the work.
- [Guest break drops are lost](done/guest-break-drops-recovery.md) — **Medium** — healed by the re-report; measured live.
- [Sync cadence review](done/sync-cadence-review.md) — **Medium** — every row measured; pins re-run 24/24.
- [Treatment gore presentation carried](done/treatment-gore-presentation-carried.md) — **Low** — pins re-run: 30 + 29 green.
- [Tab opens the backpack then closes](done/tab-backpack-open-close-immediately.md) — **Medium** — real Tab press; stays open.
- [Remote player medical panel](done/remote-player-medical-panel.md) — **Medium** — native WoundView reuse; read on frames.
- [A remote player carries no character](done/1.0-remote-players-carry-no-character.md) — **High** — the clone takes the member's own character; both rows read.
- [Turret stray fire after reload](done/turret-stray-fire-after-reload.md) — **Medium** — transient trap replay removed; tests re-run.
- [The host decides enemy hits on remote players](done/enemy-hit-determination-local.md) — **High** — the victim judges its own hit.
- [The id resume reads one source](done/id-resume-sources-still-unseeded.md) — **Medium** — both id carriers seed the one namespace.
- [Guest pending-report fallback](done/guest-report-fallback-first-resend.md) — **Low-Medium** — 5 s entry phase; tests pin the two.
- [Recipe unlock has no fallback](done/recipe-unlock-fallback.md) — **Medium** — healed on the 60 s cycle; read in two processes.
- [Remote Medical and visibility](done/remote-context-menu-medical-visible-when-target-not-visible.md) — **Medium** — title-only out of sight, both ways.
- [UI text moves to embedded JSON, mods add languages](done/localization-json-resources-and-mod-languages.md) — **Medium-High** — data, not C#; read live.
- [The console's own replies are English only](done/console-command-replies-bilingual.md) — **Medium** — keyed lines; read live.
- [Steam send-limit refusal floods the log and wedges the host](done/steam-transport-send-limit-runaway.md) — **High** — gated; row 5 is the platform residual.
- [Random rolls in a cross-player item use](done/cross-player-item-use-random-determinism.md) — **High** — rows 1–2 read, 3–5 settled, 8 a user residual.
- [Remote medical CPR (KrokMP custom)](done/remote-medical-cpr.md) — **Medium** — four stages; every row read, `Good` included.
- [A member's drill-pod descent regenerates a layer of its own](done/pod-descent-on-a-member-regenerates-locally.md) — **Medium** — routed, answered, ruled.
- [Who skips the intro cover, and when](done/launch-intro-cover-policy.md) — **Low** — one named decision; five rows read.
- [The critical heartbeat is cut off before the clip ends](done/host-heartbeat-sound-truncated.md) — **Medium-High** — closed; doubled-beat lead recorded.
- [The panel's save-and-exit writes the native save](done/layer-end-save-and-exit-native-write.md) — **Medium** — every row read; CUO cut and host gate.
- [The radiation line descends at the member's own rate](done/radiation-line-descent-rate-per-side.md) — **Medium** — fixed; read on the machine.
- [A player can watch the run as a spectator](done/dead-player-spectating.md) — **Medium** — every pivot slice landed and read.
- [Command refusals render as successes](done/console-command-refusals-render-green.md) — **Low-Medium** — typed answers; every verb read.
- [The placement failure report has no anchor](done/placement-failure-report-anchor.md) — **Low-Medium** — closed; the not-applied arm is the named limit.
- [The loading screen says what it waits for](done/loading-screen-progress-detail.md) — **Low-Medium** — the wait line is on the game's own text, read live.
- [The spectator's three superseded host rules are still wired](done/spectator-superseded-host-rules.md) — **Low** — removed end to end.
- [The document corpus audit: every page earns its place](done/document-corpus-audit.md) — **Critical** — accepted: a reader for every page.
- [The mod item's wearable declaration](done/mod-item-wearable-declaration.md) — **High** — accepted: a live body wears the declared garment.
- [Middle-click location marker](done/middle-click-location-marker.md) — **Medium** — accepted: the peer sees the same ping.
- [The decision register cannot take another decision](done/decision-register-budget.md) — **Low-Medium** — done: split by number.
- [Interaction gates judged by the two clients](done/remote-interaction-local-gating.md) — **Medium-High** — accepted: actor and target judge their own side.
- [Single-file package for the core plugin](done/single-file-plugin-package.md) — **Low-Medium** — accepted: one DLL packs the core; extensions stay separate.
- [Descent ambience parity](done/layer-descent-audio-parity.md) — **Low-Medium** — accepted: first-layer by design; the member hears it.
- [Heal restores a severed limb](done/heal-restores-severed-limbs.md) — **Medium** — accepted: restore, save survival and vignette clear.
- [A refused intent reaches the actor](done/intent-refusal-never-reaches-the-actor.md) — **Medium** — accepted: the reason reaches the player.
- [No opaque payloads in the mod API](done/mod-api-no-opaque-envelopes.md) — **Critical** — accepted: no live `byte[]`; the leaf is typed.
- [Mod-defined wire packets](done/mod-defined-wire-packets.md) — **High** — accepted: example packets reach their peers.
- [Give an item to another player](done/give-item-to-another-player.md) — **Medium** — accepted 2026-10-24; every row judged.
- [Nested member types are contracts](done/mod-content-nested-member-contracts.md) — **Medium** — accepted: a mod's own tool.
- [Content declarations by attribute](done/mod-content-attribute-declarations.md) — **High** — accepted: item + recipe materialize.
- [Two peers that materialize different content are never compared](done/mod-content-fingerprint.md) — **Medium** — accepted 2026-10-24: the mismatch is named.
- [The receiver's placement never returns to the host](done/placement-outcome-never-returns.md) — **Medium** — accepted 2026-10-24; rows 1-5 + ruling.
- [Limb install from a bag](done/container-child-limb-install-keeps-a-contained-record.md) — **Low-Medium** — accepted.
- [S4 — Multiplayer restore and backups](done/save-multiplayer-restore-and-backups.md) — **High** — closed 2026-10-24: all stages and rows.
- [S4.1 — Restore claim](done/save-guest-restore-claim-and-legacy-store-retirement.md) — **High** — accepted 2026-10-24: the IP-direct claim rows.
- [S4.2 — The restore account surface](done/save-restore-account-surface.md) — **High** — accepted 2026-10-24: row 2's ambiguous claim.
- [A drink measurement can run a destructive action](done/drink-measurement-destructive-use-action.md) — **Medium-High** — accepted: classified first.
- [Four tracked docs carry code-page mojibake](done/docs-mojibake-cleanup.md) — **Low** — restored 2026-10-24; six files, no damaged bytes left.
- [Enter opens the console as plain chat](done/enter-key-opens-plain-chat.md) — **Low** — accepted 2026-10-24: E2 passes after the guard fix.
- [Native-binding session parity](done/mod-native-binding-handshake-parity.md) — **Medium** — accepted 2026-10-24: the Admin row renders.
- [Cheat permission and the op commands](done/cheat-permission-and-op-commands.md) — **Medium-High** — accepted 2026-10-24: the IP-direct row passed.
- [A typo in a rule's config value silently widens it](done/config-clamp-silently-widens-rule-levels.md) — **Medium-High** — accepted: fallback first.
- [The delivery-checklist gate reads no census](done/delivery-checklist-gate-census.md) — **Low** — accepted 2026-10-24; two censuses now guard it.
- [Live tickets cite the deleted `docs/api/` pages](done/stale-api-doc-paths-in-live-tickets.md) — **Low** — swept 2026-10-24; paths resolve.
- [The console completes only what you may run](done/console-completion-hides-what-you-cannot-run.md) — **Medium-High** — accepted in `20261024-c`; hidden word
- [/gamerule joins the op family](done/gamerule-joins-the-op-family.md) — **Medium-High** — accepted in `20261024-b`; a granted member changes rules.
- [A host rule is read and changed with `/gamerule`](done/gamerule-host-rule-command.md) — **Medium-High** — accepted in `20261023-j`; `/hostrules` gone.
- [The give gesture respects the player's own UI](done/give-gesture-own-ui-and-center-use.md) — **Medium-High** — accepted in `20261023-j`; row 7 read last.
- [A refused child of a restored container keeps its id](done/restore-refused-child-keeps-its-id.md) — **Low-Medium** — `20261023-i`; it falls to the ground.
- [Who may operate another player's backpack](done/remote-backpack-access-policy.md) — **Medium** — accepted in `20261022-d`; one three-way rule.
- [The archive's two id carriers can disagree](done/id-carriers-can-disagree-about-placement.md) — **Low** — accepted in `20261022-c`; one placement per id.
- [Members do not arrive together on a new layer](done/layer-descent-spawn-separation.md) — **Medium** — accepted in `20261021-j`; old-layer positions refused.
- [A layer change pulls members back to the menu](done/layer-change-menu-round-trip.md) — **Medium** — accepted in `20261021-i`; the group loads together.
- [Enemy sync per-row roster adoption](done/enemy-generation-pairing-late-join.md) — **High** — accepted in `20261021-g`.
- [The snapshot overtakes the item reports](done/snapshot-overtakes-item-reports.md) — **Medium** — the fact now goes first; `20261025-c` read zero divergence.
- [A craft report never retires a carried material](done/craft-carried-fact-retirement.md) — **Medium** — `20261025-d` read the removals at zero divergence.
- [A container child moved into a slot loses its container fact](done/container-content-event-gap-on-repick.md) — **Medium** — accepted in `20261025-b`.
- [A pending-drop pickup reports only a slot re-home](done/pickup-early-return-kernel-relocation.md) — **Low-Medium** — accepted in `20261025-b`.
- [A health-usable liquid in a drinkable container](done/topical-live-stack-family-order.md) — **Low-Medium** — accepted in `20261020-b`.
- [A member that lost its body to a layer change](done/layer-change-member-recovery.md) — **Medium** — accepted in `20261025-a`; the entry is re-asked.
- [Limb-tool protections weaker than recorded](done/limb-tool-family-protection-gaps.md) — **High** — accepted; the picked limb is served, the other refused.
- [An item id can be re-issued after a restore](done/item-id-counter-is-not-resumed-by-a-restore.md) — **High** — accepted; the restore resumes the counter.
- [Guest frame rate lower than host](done/guest-frame-rate-lower-than-host.md) — **Medium** — accepted; the guest's pump was not lower.
- [The off-screen arrow's label escapes the screen edge](done/offscreen-arrow-label-clipping.md) — **Low** — accepted; four edge frames, corner clamp.
- [The item data read verb](done/item-data-read-commands.md) — **Medium-High** — accepted; rows 5b and 6 on a three-client session.
- [Online UI layout and input detail pass](done/online-ui-layout-and-input-detail-pass.md) — **High** — accepted; the dropdown list and the top-edge title bar.
- [The member reports that still have no bound](done/member-report-bounds.md) — **Medium-High** — the census rows with no anchor.
- [Health on every client, reconciled to the host](done/health-simulation-and-host-authority.md) — **Medium-High** — accepted; the host model and its cost.
- [An item's identity across a transform](done/item-identity-across-transforms.md) — **High** — accepted; applied and taken-off items keep their id.
- [Heal restores severed limbs and clears hollow](done/heal-command-limb-and-hollow-restore.md) — **Medium** — the owed save/reconnect row passes.
- [A /heal reset cannot restore host vitals](done/heal-reset-does-not-restore-host-owned-vitals.md) — **High** — the applied event restores them.
- [/heal resets a player's state as a cheat command](done/heal-cheat-command-state-reset.md) — **Medium-High** — accepted; full reset, dead revived.
- [Paired controls and page scroll](done/online-ui-paired-controls-and-page-scroll.md) — **Medium-High** — accepted; the frame is the user's look.
- [Interactive in-game command console](done/in-game-command-console-interactive.md) — **High** — accepted; the overlay, the suggestions and the history.
- [Command console ESC interception](done/command-console-esc-not-intercepted.md) — **High** — accepted; the one-frame suppression holds and releases.
- [Item and entity data commands](done/item-and-entity-data-commands.md) — **Medium-High** — `/data`, `/give` and `/summon`; all ten rows accepted.
- [The full test suite takes four minutes](done/test-suite-wall-clock.md) — **Medium** — the measured two phases and the host bound behind a slow run.
- [The `/give` command](done/give-item-to-a-player-command.md) — **Medium-High** — the SNBT give and the destination ladder; all twelve rows accepted.
- [The item state language](done/snbt-state-language.md) — **High** — decision 264's SNBT parser, paths and completion; accepted by batch `20261018-q`.
- [Mod content ceiling](done/mod-content-ceiling.md) — **High** — the platform inventory: every stage cut, Part 3.C parked.
- [Source, permission and data checks](done/validation-and-source-checks.md) — **Medium-High** — accepted; every machine row read.
- [The radiation line stops above the layer floor](done/radiation-line-floor-stop.md) — **Medium** — a host switch, default on.
- [The version shows the build's commit](done/version-string-build-suffix.md) — **Low** — the log, the UI and the tools.
- [A break log line names the wrong shape](done/block-break-log-names-the-wrong-shape.md) — **Low** — it names the shape it judged.
- [The body census should name a carried item's own instance id](done/item-census-own-instance-id.md) — **Low-Medium** — the id a write target asks for.

- [Host rules reach the members, and both sides check](done/host-rules-replication.md) — **Medium-High** — accepted; the announcement and the two-sided check.
- [Online UI art and controls are placeholders](done/online-ui-art-and-controls-overhaul.md) — **High** — accepted; the blocks read and size as declared.
- [The item data write verb](done/item-data-write-commands.md) — **Medium-High** — `/data set` for the holder; a member's write is the host's rule.
- [Crafting-quality labels for mod content](done/mod-crafting-quality-labels.md) — **High** — accepted; the item surface plus a load-time reference check.
- [A null collection in a content payload must mean "none"](done/mod-payload-null-collection-tolerance.md) — **Medium** — accepted; both ends answer for it.
- [Content kinds with no provider](done/mod-content-kind-with-no-provider.md) — **Medium-High** — accepted; the vocabulary names what binds.
- [Typed seams, not object handles](done/mod-api-typed-seams.md) — **Critical** — accepted; one typed projection per operation; a framework seam left.
- [Content registration carries its type](done/mod-content-typed-registration.md) — **Critical** — accepted; a typed definition instead of an opaque payload.
- [Dropped mod command requests](done/mod-command-request-timeout.md) — **Low** — accepted; the request deadline and the bounded pending map.
- [Session control convergence](done/session-control-convergence.md) — **Medium** — accepted; the bounded scene re-report window and the re-ack loop.
- [World-entry trap layout staleness](done/trap-layout-entry-snapshot-staleness.md) — **Low-Medium** — accepted; the send path re-derives the live table.
- [Trap-layout snapshot recovery](done/trap-layout-snapshot-recovery.md) — **Medium** — accepted; the 60 s repair re-derives and re-sends the layout.
- [Namespaced ID system](done/id-system-namespaced-ids.md) — **Medium** — accepted; the `ContentId` vocabulary.
- [CUCoreLib migration support](done/cucorelib-migration-support.md) — **Medium** — accepted; the typed KrokMP content seams.
- [Adaptive report rate — roadmap](done/global-adaptive-report-rate-flow-control.md) — **Medium** — accepted; stages 1-4 landed.
- [Adaptive report rate — Stage 1](done/global-adaptive-report-rate-stage-1-global-governor.md) — **Medium** — accepted; taxonomy and the shared governor.
- [Adaptive report rate — Stage 2](done/global-adaptive-report-rate-stage-2-traffic-bandwidth.md) — **Medium** — accepted; traffic and bandwidth estimates.
- [Adaptive report rate — Stage 3](done/global-adaptive-report-rate-stage-3-cumulative-streams.md) — **Medium** — accepted; cumulative coalescing.
- [Adaptive report rate — Stage 4](done/global-adaptive-report-rate-stage-4-high-frequency-domains.md) — **Medium** — accepted; item/fluid/trader cadence.
- [Global unified projection framework](done/global-projection-framework.md) — **High** — accepted; the rebuildable-domain contract.
- [The root README as a language pair](done/readme-language-pair.md) — **Low-Medium** — English-first entry and Chinese counterpart.
- [A game-side throw inside a scope-entering patched frame latches CallContext off](done/call-context-scope-leak.md) — **High** — accepted; one line per leak.
- [A mod item that declares no tags throws inside the game's own frames](done/mod-item-with-no-declared-tags-throws.md) — **High** — accepted on both peers.
- [The history carries machine identifiers](done/purge-machine-identifiers-from-history.md) — **High** — rewritten and force-pushed; a check, not a gate.
- [The records carry the machine's real Steam ids](done/acceptance-records-carry-real-steam-ids.md) — **Medium** — swept; its gate refused (261).
- [Mod-authored effects](done/mod-authored-effects.md) — **High** — accepted; the drink effect lands on the drinker and both guards were driven.
- [Mod-authored item actions](done/mod-item-authored-actions.md) — **High** — accepted; the cross-player limb chain runs it on the treated client.
- [A declared behaviour with no function](done/mod-declared-behaviour-with-no-function.md) — **High** — accepted; both reporting paths and the tile refusal.
- [The item declaration reaches every field the game reads](done/mod-item-declaration-parity.md) — **High** — accepted; the gate judged on both peers.
- [Cross-player solid food from the game's own data](done/mod-cross-player-solid-food-semantics.md) — **High** — accepted; row 5 judged on the machine read.
- [Remote inventory native parity rework](done/remote-inventory-native-parity-rework.md) — **Critical** — accepted; row 7's favourite half judged.
- [A favourite mark is local and saved](done/favourite-marks-are-local-and-saved.md) — **High** — accepted; the gesture half included.
- [A removed limb component stays on the body](done/medical-removal-limb-component-not-applied.md) — **Critical** — accepted; rows 1-6.
- [A live body under the medical focus runs native components](done/display-clone-limb-component-runs-native-start.md) — **High** — accepted.
- [A state that names no kind reads as an injection](done/medical-state-names-no-kind.md) — **Critical** — accepted; row 4 re-ran green.
- [Layer changes drop members and storm the log](done/layer-change-member-dropout.md) — **Medium** — both members held when both are parked.
- [A member out of the world warns once per clone per frame](done/remote-clone-warning-storm-on-member-dropout.md) — **Medium** — bounded per subject.
- [Container moves reach the viewer as a snapshot](done/container-move-snapshot-only-sync.md) — **Medium** — classifies on the departure; control now read.
- [A same-frame second drop overwrites the pending report of the first](done/drop-pending-single-slot-overwrite.md) — **Medium** — world half passes 2/2.
- [A second drop report at the same position loses its world object](done/second-drop-report-loses-its-world-object.md) — **Medium** — no proxy is adopted.
- [Local item lands inside a remote display proxy](done/local-item-into-remote-display.md) — **Medium** — the seam refuses a display-proxy target.
- [Guest command loss is not reconciled](done/guest-command-loss-reconciliation.md) — **Medium** — the unacknowledged item reports re-report until judged.
- [An item can be operated on before its creation is registered](done/item-creation-registration-first.md) — **Medium-High** — creation first; tombstone.
- [Enemy snapshot binding has no recovery path](done/enemy-snapshot-binding-recovery.md) — **Medium** — the spawn-anchor key and the repair carrier.
- [World/layer generation identity](done/world-layer-generation-identity.md) — **Medium** — the run baseline rides the cell-keyed reports.
- [Remaining generation-relative families](done/generation-identity-remaining-families.md) — **Medium** — trap layout and entity creation.
- [Runtime-created entity spawn backfill](done/runtime-entity-spawn-backfill.md) — **Medium-High** — the accepted-creation table and the one template path.
- [Unrepresentable runtime creations are rejected](done/runtime-entity-creation-rejection.md) — **High** — the creator's copy is destroyed.
- [World determinism fingerprint](done/world-determinism-world-fingerprint.md) — **High** — the entry and post-mutation pairs agree.
- [A member's generation spanning the host's absence](done/guest-generation-segments-over-host-absence.md) — **High** — host-wait yields are not segments.
- [Guest block mutations: periodic re-report](done/guest-block-mutation-re-report.md) — **High** — the pending table and 60 s pump.
- [Re-entering member generates before the restored baseline](done/reenter-baseline-adoption.md) — **Medium-High** — the invite carries the baseline.
- [A Continue after a run opens a stale world](done/layer-mod-baseline-divergence-on-continue.md) — **High** — the Continue target moves on a run's first cut.
- [Sandboxed clients: NullReferenceException bursts](done/sandbox-client-null-reference-bursts.md) — **Low** — out-of-world item streams; re-entry converges.
- [Host classifies generation enemies as runtime spawns](done/enemy-runtime-spawn-classification.md) — **Medium** — one rule recorded at the entity's Start.
- [Block-damage table capacity alignment](done/block-damage-table-capacity-alignment.md) — **Medium** — CUO's second registry is deleted.
- [Recipe `// args:` gate and CRLF working trees](done/recipe-args-crlf-gate.md) — **Medium** — a CRLF checkout feeds `\r` into the last argument.
- [Trap destruction drop quantity desync](done/trap-destruction-drop-quantity-desync.md) — **Medium** — drops ride the block-damage message.
- [Block-break first-writer-wins](done/block-break-first-writer-wins.md) — **High** — the dual-side confirmation.
- [An earthquake's clock write ends an acceleration](done/world-acceleration-quake-direct-write.md) — **Medium** — the host adopts it, vanilla-style.
- [World-time acceleration is gated on being asleep](done/world-time-local-initiation.md) — **Medium** — local-first initiation; the reset is superseded.
- [Manual world-speed permissions](done/world-speed-control-permissions.md) — **Medium** — host policy gates manual controls, not sleep automation.
- [Manual world acceleration must not end when a player moves](done/world-acceleration-survives-movement.md) — **High** — only announced speeds own the clock.
- [The backlog index duplicates its tickets](done/backlog-index-summary-duplication.md) — **Low-Medium** — the index is a pointer table.
- [Composition root feature modules](done/composition-root-feature-modules.md) — **Medium** — feature modules, one reset contract, binding gate.
- [Evidence matrix fat rows](done/evidence-matrix-fat-rows-split.md) — **Low-Medium** — a count plus the evidence file.
- [Snapshot size reduction](done/snapshot-size-reduction.md) — **Low** — a string table for definition ids.
- [DI cycle guard / diagnostics](done/di-cycle-guard.md) — ValidateOnBuild and the re-entrancy guard.
- [The one-top-level-type gate sees every modifier](done/source-shape-gate-modifier-blindness.md) — **Medium** — seven files split; samples pin the matcher.
- [A gate that keeps a run off a machine its owner is playing on](done/session-environment-gate.md) — **High** — refuses while a game process runs.
- [Systemic save and backup management](done/systemic-save-backup-management.md) — **Medium** — the backup/restore layer's roadmap.
- [S3.6 — Solo menu-exit trigger](done/save-solo-menu-exit-trigger.md) — **Medium** — the leave action is intercepted and replayed.
- [Run clock is not sent to a mid-run joiner](done/save-run-clock-not-sent.md) — **Low-Medium** — the clocks ride their own message, read at the send point.
- [S4.3 — Starting supplies for a new player](done/save-new-player-starting-supplies.md) — **High** — the body-identity policy and the entry-group hold.
- [Agent acceptance workflow — foundation](done/agent-acceptance-workflow-foundation.md) — **High** — the acceptance area, preflight and rules.
- [Test suite parallelization](done/test-suite-parallelization.md) — **Medium** — the parallelism contract and splits.
- [In-game command console](done/in-game-command-console.md) — **Low** — the modal UI console.
- [Player-list polish](done/player-list-polish.md) — peer-id disambiguation.
- [Guest-mined block ghost fragments](done/guest-mined-block-ghost-fragments-on-host.md) — air writes clear stale damage.
- [Duplicate unsynced item drops](done/guest-tree-extra-unsynced-drops.md) — same-id materialization dedup.
- [Guest-mined item physics desync](done/guest-mined-item-static-physics-desync.md) — same-id materialization dedup.
- [Remote ragdoll state not visible](done/ragdoll-state-not-visible-to-remote.md) — the X ragdoll is visible remotely.
- [Ragdoll limb pose not synced](done/ragdoll-limb-pose-not-synced.md) — limb poses ride the player stream.
- [Name tag font and edge padding](done/name-tag-font-position-edge-padding.md) — head-anchored, UI-safe markers.
- [High sleepiness squint remotely](done/high-sleepiness-squint-not-visible-remotely.md) — vitals ride the 1 Hz snapshot.
- [Host close-room safe exit](done/host-close-room-safe-exit.md) — the host's safe exit.
- [Configuration profile templates](done/config-profile-templates.md) — the template system.
- [IP-direct display-name validation](done/ip-direct-name-validation.md) — validation for IP-direct joins.
- [World-time manual acceleration](done/world-time-manual-acceleration.md) — the acceleration policy.
- [Player colors and head tags](done/player-color-head-tags.md) — color-only head tags.
- [Item snapshot version gating](done/item-snapshot-event-version-gating.md) — event-version gating.
- [Architecture split pass](done/architecture-split-pass.md) — the architecture split.
- [Typed kernel migration](done/typed-kernel-migration.md) — the typed deterministic kernel.
- [Native content sync coverage](done/native-game-content-sync-coverage.md) — native game-content coverage.
- [Adapter capability ports](done/adapter-capability-ports.md) — **Medium** — ten ports; the aggregate declares nothing.
- [Application layer: first slice](done/application-layer-first-slice.md) — **Medium** — command gateway and the kernel replication move.
- [Two censuses that drifted](done/catalogue-and-manifest-census-drift.md) — **Low-Medium** — orphan catalogue keys and the selfcheck index, gated.
- [Checkpoint chunks vs the run epoch](done/checkpoint-run-epoch-validation.md) — **Low-Medium** — the join instruction carries the run identity.
- [Command completion by id/name](done/command-id-name-completion.md) — **Medium** — canonical id, bare path or display name.
- [Command registration attribute refactor](done/command-registration-attribute-refactor.md) — **Medium** — the console registry and mod API.
- [Command tree and completion](done/command-tree-resource-location-selector.md) — **Medium** — tree, catalog and bracket filters.
- [Composite command semantics](done/composite-command-sequential-semantics.md) — **Medium** — declaration order on one copy.
- [Feature-matrix tooling has no path gate](done/feature-matrix-tool-path-gate.md) — **Low-Medium** — the tool literals and both column lists are gated.
- [Full-qualified name cleanup](done/full-qualified-name-cleanup.md) — **Low** — a using-directive sweep.
- [Game-update contract toolchain](done/game-update-contract-toolchain.md) — **High** — game-assembly snapshot, classified diff, report.
- [Legacy wire DTOs](done/legacy-wire-dto-slice.md) — **Medium** — the kernel <-> wire vocabulary moves into the layer; materialization stays.
- [Mod API contract governance](done/mod-api-contract-governance.md) — **Medium-High** — visibility rule, stability levels, API baseline.
- [Mod data sync model](done/mod-data-sync-model.md) — **Medium** — the mod-data scope seam.
- [Native-binding mods declare it](done/mod-native-binding-declaration.md) — **Medium** — the tier model and the manifest declaration.
- [ModService ↔ GameAdapter DI cycle](done/mod-service-gameadapter-di-cycle.md) — fixed by injecting ModStatusStore.
- [Network traffic baseline](done/network-traffic-baseline.md) — **Medium** — frame stats and byte baselines.
- [Normative requirements as gates](done/normative-style-unit-test-gates.md) — **High** — the Roslyn gate and rule inventory.
- [Patch bridge domain ports](done/patch-bridge-domain-ports.md) — **Medium** — per-domain ports; the aggregate is frozen.
- [Projection failure auto-recovery](done/projection-failure-auto-recovery.md) — **High** — the dirty/rebuild loop.
- [Protocol frame validation](done/protocol-frame-validation.md) — **High** — the unified frame validator.
- [Legacy View-items remote detail](done/remove-legacy-view-items-remote-inventory-detail.md) — **Low** — the inline path is removed.
- [Restore live-object row loops](done/restore-live-object-loops-containment.md) — **Low** — the last three restore loops are contained.
- [Restored entity row containment](done/restored-entity-row-containment.md) — **Low-Medium** — a throwing row costs only itself.
- [Dead runtime-entity relay API](done/runtime-entity-dead-api-cleanup.md) — **Low** — the relay chain is deleted.
- [S1 — Save format and world repository](done/save-format-and-world-repository.md) — **High** — no gameplay wiring.
- [State-stream bandwidth reduction](done/state-stream-bandwidth-reduction.md) — **Medium** — the guest's own entry is not echoed.
- [Sync completeness audit](done/sync-event-and-periodic-fallback-coverage-audit.md) — **High** — the 64-row evidence matrix.
- [WorldStateMessageService split](done/world-state-message-service-split.md) — **Low** — guest block bookkeeping moved out.
- [In-process session driver](done/session-driver-in-process.md) — **High** — create/join/start driven through the Online UI's own controls.
- [Host sleepiness posture desync](done/host-severe-sleepiness-posture-desync.md) — **High** — the leg-speed multiplier rides the snapshot.
- [Host fall-injury mouth desync](done/host-fall-injury-mouth-expression-desync.md) — **Medium** — head/mouth state rides the snapshot.
- [Carry vertical placement asymmetry](done/carry-piggyback-vertical-placement-asymmetry.md) — **Medium** — riders publish the torso anchor.
- [A dead or unconscious carried body stops simulating](done/carried-unconscious-body-simulation.md) — **Medium** — vitals advance behind the pinned pose.
- [Carry rider position smoothing](done/carry-piggyback-rider-position-smoothing.md) — **Critical** — the rider must stay attached on every view.
- [Carrier sit while carrying](done/carrier-sit-while-carrying.md) — **Medium** — the carrier half of the family.
- [Idle-sit suppression while carried](done/carried-player-idle-sit-suppression.md) — **Medium** — the native sit pose is suppressed.
- [Carried rider's own body stops simulating](done/carried-rider-own-body-stops-simulating.md) — **Critical** — the rider's own client keeps simulating.
- [Guest container ghost drops on host](done/guest-container-contents-ghost-drops-on-host.md) — **Medium** — clone proxies lose instance ids.
- [Carried-inventory registration](done/carried-inventory-registration-re-report.md) — **Medium** — the absolute re-report window.
- [CUO launcher button covers the view](done/cuo-launcher-button-obscures-the-view.md) — **Medium** — idle fade to semi-transparent.
- [Remove the Online UI console page](done/remove-the-online-ui-console-page.md) — **Low-Medium** — the `/` overlay is the only console.
- [Online UI panels asked for alphaBlend false](done/online-ui-panels-request-alpha-blend-false.md) — **Low-Medium** — every themed frame blends.
- [The window title must use the game's official Chinese name](done/official-game-name-in-window-title.md) — **Medium** — the localized title.
- [Host eating sound on the guest](done/host-eating-sound-not-heard-on-guest.md) — **Medium** — the consume family rides the one-shot event.
- [Metal-scrap placement sound on guest](done/host-metal-scrap-block-place-sound-not-synced-to-guest.md) — **Medium** — sounds ride the sound event.
- [Guest hears only some block-break sounds](done/guest-hears-only-some-block-break-sounds.md) — **Medium-High** — the break was silent on the other side.
- [Layer time is not carried](done/save-layer-time-not-carried.md) — **Low-Medium** — the continued layer resumes its timer once the generation finishes.
- [Restore account arm release](done/restore-account-arm-release.md) — **Low** — every release path accounts for its own live-world half.
- [World and backup management surface](done/world-and-backup-management-surface.md) — **Medium** — the world/backup picker and the player-chosen restore.
- [S4.4 — Interval autosave and recovery](done/save-interval-autosave-and-backup-recovery.md) — **High** — retention and backup promotion.
- [Guest partial block damage re-report](done/guest-partial-block-damage-re-report.md) — **Medium** — the absolute re-report and the per-cell merge.
- [Partial-damage report vs the live delta](done/partial-damage-delta-report-overlap.md) — **Low-Medium** — damage is accounted per sender.
- [Trap/entity action divergence](done/trap-action-divergence-hardening.md) — **Low-Medium** — row verdicts instead of exceptions.
- [Remote medical panel acceptance issues](done/remote-medical-panel-acceptance-issues.md) — **High** — accepted in `20261023-b`: ramp, breathing, ECG, icons.
- [Remote fentanyl desync](done/remote-fentanyl-injection-and-medical-panel-desync.md) — **Critical** — accepted in `20261023-b`.
- [The remote panel's alarm follows the viewer](done/remote-medical-panel-alarm-follows-viewed-player.md) — **High** — accepted; follows the displayed body.
- [The remote panel's header shows the viewer](done/remote-medical-panel-header-shows-viewer-identity.md) — **High** — accepted in `20261024-a`.

### Watchlist

- [Architecture watchlist](watchlist/architecture-watchlist.md) — files near the 600-line gate.
