# Maintenance handoff

The December 2 handoff starts from `08f83a739` on `master`. The playable
co-op candidate for game version 1.0.2 was built from `df7dd2aeb`.
Read the [working agreement](../../AGENTS.md) first, then use this page to
find the current evidence, choose the next task and bring up verification.

## CUO goal

Preserve native interactions in multiplayer, give the online window the
game's own visual language and make the chat and command surface useful to
players and mods alike. The owner approved this direction on December 13,
2026. Resume at the first unfinished item after checking the working tree.

1. **Implemented, pending live checks: player-facing controls.** Empty Enter
   intentionally closes chat. Notices fade but remain in scrollback. Command
   recall, caret-aware item data completion, native row shading, read-only
   guest browsing and independent mod windows have regression coverage. Check
   IME, pointer hit areas, scaling, window dragging and focus together in game.
   Include the [co-op log, drag cues and room rules](#multiplayer-interaction-review).
2. **Next: shared interactions.** Make the host commit each scrap payment
   and the resulting progress together, then track charger slot ownership.
   Check both in a two-client session. Rejection and restore guards are in
   place; see [cases and remaining limitations](#shared-interaction-risks).
   For player inventory work, start with [remote liquid transfer](#game-102-follow-up).
3. **Extension points.** Share command syntax across parsing, suggestions,
   usage and mod registration. Add private messaging and replies with explicit
   recipients. Offer native layout controls to mods without requiring a new
   window implementation. See [Mod API follow-up](#mod-api-follow-up).

## Runtime migration

December 13 working tree based on `260f085bf` (uncommitted): all 15 `src/`
projects target `netstandard2.1`. Tests and standalone tools target .NET 10.
Use the .NET 11 SDK and .NET 10 Desktop Runtime for development. Rebuild mods
against the new Abstractions, especially callers passing binary `ModValue`
data. The shared Microsoft.Extensions 3.1.32 contract, network protocol and
archive schemas did not change.

`SelectUnityRuntimeAssets` in the Plugin project selects six Standard 2.0
runtime DLLs for existing dependencies. Unity Mono lacks standalone assemblies
expected by Mapster and JSON. The 2.1 AsyncInterfaces asset binds `ValueTask`
differently from Tasks.Extensions. JSON and Mono also disagree on memory type
identity, so keep the stream boundary in `SaveArchiveJson`, including salvage.
`tools/plugin-files.ps1` reads the dependency manifest and excludes libraries
owned by the game or loader. After changing dependencies, build Release and run
`pwsh -File tools/mono-smoke/Run.ps1 -GameDir "<game-dir>" -Configuration Release`.

Debug and Release builds, 7,078 behavioral tests and 844 repository checks
passed, none skipped. Solution format verification and `git diff --check`
passed. All 15 probes passed in a separate process using the game's Mono
6.13.0. Release plugin SHA-256:
`8BA66D56F6C1D26A7A8F14C13300F9D80DE71E426D2DAF848826ACC2C6E54EE2`.
Verified player ZIP `260f085bf-dirty-std21` SHA-256:
`307A40CAA4F4710933EB592C2F74151C923570808C546E5D4B3A554AF9E44D3E`.
No deployment or live acceptance for this build. The older results below
apply only to the artifacts named there.

## Start here

1. Check `git status --short --branch` and `git log -1 --oneline` against the
   checkout you will edit. Read the [backlog](../backlog/README.md) for active
   tickets and the [release adaptation audit](release-baseline-audit.md) for
   observed gaps. At handoff, Todo, In progress and Review contained no
   tickets. The Future section is optional work and the Watchlist tracks
   longer-term observations. The [architecture debt ledger](../architecture-debt.json)
   was empty after the character and item service split.
2. Follow the [architecture map](../architecture/current.md) and
   [design index](../design/INDEX.md) for the system being changed. Trace a
   defect from the player action through the native game, adapter and domain.
   Confirm which client owns the affected decision before changing the path.
3. Read the [acceptance instructions](../acceptance/AGENTS.md) before live
   work. This checkout also has ignored `AGENTS.local.md` files at the root
   and under `docs/acceptance/` for installations, routing and local evidence.
   When changing agents, pass the root instructions and this handoff as the
   first reading. Use the active workflow in the checkout.

## Candidate and measured coverage

The verified Steam game build is `26666273`. The installed
`Assembly-CSharp.dll` and build reference have SHA-256
`48C7F2296FC4A659FAAE3B1822884CA5B7FF73D6767EF159E6A6C2BC0B2D38F1`.
The game reports assembly version `0.0.0.0` across different builds. Check
the binary hash and the native source version before relying on a dated
reading. The formal-version audit compared the Demo, 1.0 and 1.0.2 native
sources and links findings by game system. [Release adaptation audit](release-baseline-audit.md),
[game update runbook](game-update-runbook.md).

| Verification | Artifact and result |
| --- | --- |
| Code | Solution build and format verification passed. 6,832 behavioral tests and 842 repository checks passed. Build emitted two existing `MSB3270` Steamworks.NET architecture warnings. |
| Latest complete milestone | `release-milestone-20261201-03` on `1dae6011f` ran all 69 cases and passed 67 in 1,235.0 s through cleanup. Failed cases were `world-census` after descent and `last-layer-gate` at cargo extraction. Three-player Continue, host crash recovery and cargo reconnect all passed. |
| Candidate core | `core-candidate-20261201-02` on `df7dd2aeb` passed 9/9 in 179.4 s through cleanup. |
| Candidate focused | The original failing layer baseline, census, Continue, late join and cargo reconnect passed 5/5 in 173.4 s. A separate boxed pair passed fresh descent, census, lab surgery, ending and endless reset 5/5 in 233.8 s. These runs cover both milestone failures. |
| Candidate Steam ZIP | Two owning Steam accounts installed the same 42-entry ZIP in isolated copies, joined one world and loaded Music Share. Both verified 317 native patch targets and logged zero errors. Elapsed time was 39.6 s. The two-account check is opt-in. |

The core and focused runs are the exact-build acceptance for `df7dd2aeb`.
The latest single full run used the preceding product build. See the
[December milestone results](../evidence/verification.md#december-1-milestone-follow-up)
and [packaged install evidence](release-baseline-audit.md#clean-release-install).
Candidate qualification produced a local ZIP for testing.

## Recent changes to understand

| Area | Decision and regression |
| --- | --- |
| Stock building placement, `df7dd2aeb` | Native structure placement initially spawned dynamic Ground colliders that drifted before entity-placement queries. A medical crate changed the first animal-corpse overlap and shifted later random draws. The adapter holds only newly generated structure bodies through placement and releases its added constraints on exit. Host baselines carry the mode, and older saves replay their original mode until the next layer. The fixed seed gave 2,195 buildings on both clients. [Stock building ticket](../backlog/done/1.0-stock-buildings-diverge-after-descent.md) |
| Cargo reconnect, `794fb72f3` | A valid empty item list still carries character state, including embedded cargo. An IP identity can adopt its prior snapshot once its old transport link is gone, even if the roster still says InWorld. Re-entry was checked with the same body and no carried items. [Cargo ticket](../backlog/done/1.0-cargo-pod-advances-a-guest-alone.md#empty-inventory-on-ip-reconnect) |
| Moving pistons, `26df164b6` and `482c64890` | Contact with a horizontal piston is local to the body. The host owns displacement of shared ground items. The staged probe verified guest-only extension and reconvergence after host motion. [World objects design](../design/game/world-objects.md#horizontal-pistons-in-102) |
| Bundled mods, `1dae6011f` | Debug deployment and the player ZIP use the same manifest in `tools/bundled-mods.ps1`. Music Share needs `CasualtiesUnknownOnline.BulkTransfer.Core.dll`. The example mod is a developer fixture and Pinyin Search is included in the player ZIP. [Clean install evidence](release-baseline-audit.md#clean-release-install) |
| Acceptance fixtures | Worlds reads the visible language and complete labels. Radiation measures a simultaneous sample after initial alignment. Bandaging uses a treatable wound. Lab surgery uses the native grab, drag and hose controls, with the drag reaching beyond the game threshold. [Milestone fixtures](../evidence/verification.md#december-1-milestone-follow-up) |

The Game Adapter binds native game types. The deterministic kernel owns
replicated state, the host authors the shared world and each client judges
its player's local view, input, body and timeline. The public mod contract
lives in `CasualtiesUnknownOnline.Abstractions`. `Stable` is supported,
`Experimental` and `Advanced` have limited support, and patches against
implementation assemblies have no stability promise. [Mod API](../en/reference/mod-api.md),
[modification policy](../en/reference/modification-policy.md).

## Development and live checks

Use the commands from the [working agreement](../../AGENTS.md) for the
solution build, tests and formatting. Some driver fixtures
use a loopback `HttpListener`. A restricted test runner previously failed
while opening that listener. Confirm the test host and error before
diagnosing product behavior.

For a live check, choose the cases, run preflight, deploy to an explicit test
install and verify the embedded Git identity. Use `tools/deploy.ps1 -Acceptance`
for the test driver and `tools/package-release.ps1` for the player ZIP.
Deploy from a clean committed tree. See the [acceptance runbook](../acceptance/workflow.md)
for commands and options, including `run --suite core`, `run --suite all`
and `run-pairs`. Use a unique output path, preserve the managed clients'
per-client logs and distinguish setup time, case time and cleanup.

- During development, run focused cases for changed behavior. Core is the
  routine live and release-candidate check. Eight minutes is the desired
  full-suite budget for routine use. Current full sweeps belong at milestones.
  [Suite timing and case coverage](../backlog/done/1.0-one-acceptance-run-covers-every-case.md).
- The four-client runner launches both compatible pairs together, mutes
  them, starts their windows behind existing work and tiles the primary work
  area. Confirm cleanup and display restoration. Four clients reached 311 MiB
  of available RAM on the test machine in a historical run. Compare elapsed
  times and use serial execution when local load makes parallel timing worse.
  Some rows require a third player or restart and run as deferred cases.
- Acceptance probes execute on the Unity game thread. Keep them bounded and
  use game state or product events to wait from the runner. Read each
  client's own timestamped `BepInEx/logs/latest.log`. Confirm locale
  resolution before judging labels, and capture the affected client when
  the assertion is visual.
- Protect the user's running processes, personal install, saves, audio and
  display settings. Validate the ownership and exact path of any artifact
  before cleanup. Use recoverable moves for confirmed old artifacts.
  The pre-handoff partial backup has tracked revision `895f80871` and a
  verified Git object store. Its ignored material is of unknown completeness
  and its symlink placeholder is incomplete. Use Git for the tracked baseline.

## Remaining investigations

1. **Capture a natural boxed-host stall after Continue.** In the November 29
   four-client run on game `26666273` and CUO `f973bad443`, both clients had
   completed native generation and entered `InWorld` before the stall. The
   host completed world-fact restore at 19:16:17.181, saw the member enter at
   19:16:39.500 and sent its world-entry snapshots. The last host log was
   at 19:16:41.481; the member then ended its session at 19:16:56.642 on the
   15-second host-silence watchdog. This is a post-generation interruption,
   not evidence that generation hung. No natural thread dump identified the
   blocked path. [Four-client baseline](../backlog/done/1.0-one-acceptance-run-covers-every-case.md#four-client-baseline).
   On recurrence retain the last progress rows, each client's phase and log
   tail, and local thread dumps from a managed run. A two-client pass does
   not rule out the four-client load or case history of the original incident.
   [Interruption capture](../acceptance/workflow.md#1-entry-and-scope).

   December 2 focused comparison on game `26666273` and CUO `df7dd2aeb`:
   both routes use IP direct and a boxed member, with fresh worlds per run.

   | Run | Host route | `layer-panel` | `save-continue` | `save-continue-reentry` | Wall through cleanup |
   | --- | --- | --- | --- | --- | --- |
   | `boxed-continue-candidate-20261202-02` | Boxed, no Steam | Pass, 16.6 s | Pass, 52.6 s | Pass, 89.8 s | 202.0 s |
   | `desktop-continue-candidate-20261202-01` | Desktop, Steam initialized | Pass, 20.7 s | Pass, 63.1 s | Pass, 106.1 s | 229.6 s |

   Neither run reproduced the stall. Both had zero host or member errors
   during the case windows. Host/member warning counts were 1,125/1,093 for
   the boxed-host run and 1,149/1,119 for the desktop-host run; Unity sprite
   tiling accounted for most warnings. The boxed clients logged Steam init
   errors at startup as expected for this IP-direct fixture. This was not a
   Steam-lobby check or a performance comparison.

   The preceding Sandboxie service failure reached no client-ready endpoints
   and recorded no case verdicts. The boxed run after restart confirms the
   tested launch and IP-direct paths recovered, not that the service failure
   was diagnosed or that the in-world interruption was fixed.

2. **Profile heavier play when a slowdown warrants it.** On `df7dd2aeb`,
   moving both players in one IP-direct surface session raised mean frame
   time by 0.822 ms on the host and 0.723 ms on the guest against the same
   world's idle windows. This establishes a movement baseline, not a CUO CPU
   bottleneck. Keep the current sync cadence; measure both roles and CPU
   scopes under combat or dense shared-item activity if a slowdown recurs.
   [Active-play readings](runtime-frame-baseline.md#both-players-moving-in-one-ip-direct-world).
    The later timed surface run found host enemy sync (0.44–0.45 ms/frame)
    and guest item follow (0.55–0.57 ms/frame) were the largest measured CUO
    paths for their roles. Neither grew with walking, and the earlier
    whole-frame movement penalty did not repeat.
    [Active-play hotspots](runtime-frame-baseline.md#main-thread-hotspots-during-active-play).
   Increasing the same world's follow table from 246 to 310 items raised
   guest follow time. Checking native sleep before clearing velocity skipped
   less than 1% of writes in an ordinary scene and did not reliably help.
   The call-site breakdown put about three quarters of measured time in
   lookup and standalone classification, not the correction writes. Within
   steady-state lookup, the proxy guard cost more than the index; the
   fallback was not exercised and still covers transition paths.
   [Item follow under load](guest-item-follow-profile.md). In two transition runs,
   64 new drops produced one 169–232 ms guest frame, with 101–127 ms in
   scene fallback. Restored item batches again scanned the scene once per
   row. The batch-scoped landing guard, tested by linking its source into
   the isolated candidate, cut the 64-drop case to two enumerations and a
   55–71 ms guest frame. It leaves the general fallback and sync cadence
   unchanged. The slowest 1.84–2.40 s generation intervals still need their
   own measurement; this change does not explain them.
   [Transition and batch comparison](guest-item-follow-profile.md#batch-scoped-landing-lookup).
3. **Check shared interactions against the [open risks](#shared-interaction-risks).**
   Both roles have since passed [remote nested-bag viewing](../design/items/container.md#viewing-a-teammates-nested-bag),
   [teammate blood draw](../design/game/medical.md#teammate-blood-draw-in-102)
   and [cargo indicator updates](../design/game/medical.md#embedded-cargo-on-the-wound-chart).
   Native lab extraction targets only the local body. [Piston coverage](../design/game/world-objects.md#horizontal-pistons-in-102)
   still uses staged placement and phase.
4. **Set the protocol release boundary when publishing the first official
   release.** `ProtocolVersion.Current` is still `UnreleasedBaseline`.
   Follow decision 241 for recording pre-release wire changes and for
   starting version bumps at the first official release. Run core and the
   required milestone coverage for the release artifact. [Active decisions](../decisions/active.md),
   [protocol](../architecture/protocol.md).

## Multiplayer interaction review

December 13 static comparison using dnSpyEx: the supplied `CasualtiesMP.dll`
reports `5.5.8+3a769cec4b2f829a36c41a44b3213145c77312a3`, SHA-256
`A5C00F6525068EA06A088656DA4CCF393AD76D63510278B95DA339F075E53FE9`.
The comparison was against the earlier local 5.5.0.0 tree, not a claim about
other releases. The reference is not a CUO dependency. Do not ship its code,
resources or decompilation. The following changes use CUO's own surfaces:

- `Together/PlayerRadial.cs` makes intent visible before release. CUO keeps the
  native inventory ring and [the displayed owner's name](../design/surfaces/drag-cue.md).
  Centre actions, slots and local refusals differ. An edge inset protects the
  slot radius. Verify two overlapping players, quick Tab back to one's own ring,
  and long names at each corner. A proxy fallback drop requires the native world
  branch, not just the absence of a slot. Check trade, container and world drops.
- `Together/Chat.cs` separates receipts from conversation. CUO's [co-op log](../design/surfaces/command-overlay.md)
  projects committed events locally. No text is sent, and it never asserts a
  pending native action succeeded. Check reversed transfers and reconnects.
- `Together/UIMainMenu.cs` and `RuleCategories.cs` highlight changed rules.
  CUO groups the existing census in fixed sections with per-group counts and
  per-rule resets. Guests use the announced values, not their own defaults.

Follow-ups, in ascending contract cost:

1. Compact emergency roster and direct medical entry, still governed by the
   existing distance and medical visibility rules. Avoid a second full roster.
2. Item references (`ItemChat.cs`): immutable, bounded host-derived snapshots
   with local names and plain-text fallback. `ChatMsg` is text only today.
3. Consent (`ProfileConsent.cs`): intersect native eligibility, host rules and
   target opt-in, by stable identity and action. Start with carrying and pushing.
4. Host transfer (`LobbyHostTransfer.cs`, `TransferArchive.cs`): consider a
   consenting lobby handoff first. In-run ownership, save identity, rollback
   and reconnect require separate design. No automatic migration on disconnect.

## Game 1.0.2 follow-up

Owner-supplied patch notes cross-checked against `reversing/release-1.0.2/Assembly-CSharp/`.
Source parity and historic evidence do not qualify this working tree in game.

- **Open: Shift liquid transfer.** Local `CraftingSync` and `LiquidTransfer.Finish`
  report both items. Remote `CombineItems` currently carries the pair but not the
  operator's mode. `RemoteIntentApplier` calls `Body.CombineItems` on the owner;
  `Body.cs:1344` reads that client's `expanddesc`. Reproduce with opposite key
  states. Send explicit quick/selected amount intent; choose the amount on the
  operator, recheck both containers on the owner and commit both changes. Review
  protocol compatibility and the feature matrix before changing the message.
- **Layer floor.** `WorldGeneration.cs:1138-1171` couples a local arrival to a
  shared panel. The adapter now tracks local crossings separately, leaving the
  movement setting and achievement checks native. Check a late host and an early
  guest at 50% quorum, both movement options, departure and re-entry.
- **Inventory.** Local edge placement and trade screens stay native
  (`PlayerCamera.cs:1632,2045,2100-2105`). Check trade with an open bag, no craft
  overlap and one click. Check removal from the middle of a nested bag, and an
  empty Shift transfer that should leave the bag in place. Existing [container
  evidence](../design/items/container.md) covers material routing, not all UI cases.
  Liquid tooltip rounding (`PlayerCamera.cs:1238`) must not truncate replicated amounts.
- **Earlier evidence.** See [favourite colour](../design/model/item-custody.md),
  [quest protection](../design/game/world-objects.md), [radwater](../design/game/medical.md)
  and the [state replication audit](release-baseline-audit.md). Verify the titanium
  repair remainder separately from the previous wood case. `ProstheticRepairMaterial`
  has the native 0.02 cutoff. Check spawn clearance around every member, not only
  the host: `WorldGeneration.cs:1748,2093` and `GeneratedTrapHeight` do not alone
  establish team-wide placement safety.

## Shared interaction risks

December 13 source review against the 1.0.2 assembly identified above. These
are proposed checks, not reproduced multiplayer failures. The [entity matrix](../contracts/entity-features-matrix.csv)
marks both machines `covered`; the named events do not establish full parity.
Source paths below start at `src/CasualtiesUnknownOnline.`.

1. **Scrap payment.** Native `ScrapEaterScript.OnUse` adds `item.condition`
   toward `1.5f`. `GameAdapter/Patches/TrapScrapEaterPatch.cs` (`Postfix`)
   truncates the total to a byte percentage. `GameAdapter/World/TrapStateActions.cs`
   (`ApplyScrapEater`) turns 66% back into 0.99. Have the host feed 1.0,
   wait for the guest's gauge update, then feed 0.5 on the guest. The predicted
   total is 1.49. Check payment and door state on both clients; repeat with
   concurrent feeds.
   Commit each item debit with its full-precision contribution on the host;
   derive percentages only for display. See `TryRepairDrillPod` in
   `Runtime/Session/World/TrapStateRegistry.cs` for atomic payment.
2. **Charger slots.** Native `BatteryRecharger.OnUse` binds two `items` to
   joints; `Update` charges and releases those instances. `Postfix` in
   `GameAdapter/Patches/TrapBatteryRechargerPatch.cs` reports only the first gift.
   `ApplyBattery` in `TrapStateActions.cs` clears `firstTime` and plays sound;
   `GameAdapter/Items/ItemPositionAuthority.cs` (`RefreshWorldItemStates`)
   samples condition, not occupancy. Insert a depleted battery as guest, then
   another as host. Compare slot IDs and increasing charge on both clients,
   remove one and rejoin. Have the host commit station, slot and item identity
   on insert/remove, award once and reconstruct bindings on join and Continue.
3. **Rejected events: guarded.** `Runtime/Session/World/EntityEventChannel.cs`
   and `TrapEventRelay.cs` require a successful batch before relay and drop
   presentation. A guest's non-destructive event also waits for commit before
   the host applies it. Pure visuals still pass. `EntityEventSimulationRelayTests`
   covers both origins. Destructive events need native damage observations
   first; rejection cannot undo earlier local effects or independent messages.
4. **Used medical station: guarded.** In `GameAdapter/World/`, `TrapVisualReplay.cs`
   now forwards `liveEvent` to `TrapStateActions.cs`. Only a live trigger may
   start treatment. `TrapActionClassificationTests` covers the distinction.
   Live check: Continue or join near a spent station with an injured body. Check
   `didHeal` and the spent appearance without sound or healing, then compare
   with a nearby player's live treatment.

## Mod API follow-up

- **Item address ownership:** `IInjectedItemQuery` checks the actual game-table
  definition. `ModContentResourceLocationSource` and the [console](../design/mechanics/console.md)
  distinguish an occupied vanilla key from colliding mod registrations before
  completion, parsing or creation strips the namespace.

- **Available:** `Abstractions/CommandCompletion.cs` exposes experimental
  `ResetCycle`. Set it on a structured prefix to request new candidates after
  insertion. Leave it false for final values and existing mods. See the
  [example](../en/how-to/write-console-commands.md) and `ModConsoleCommand_PrefixesRefreshCompletionAndFinalValuesStillCycle`
  in `tests/CasualtiesUnknownOnline.Tests/Mods/ModConsoleCommandTests.cs`.
- **Implemented:** `Runtime/OnlineUi/ModWindowLayout.cs` keys window placement
  and scrolling by `(modId, windowId)`. `Plugin/ModUiDrawing.cs` retains drag
  positions. Check two windows after a resize, including keyboard focus.
- **Proposed:** Keep `Abstractions/IModUiWindow.cs` callbacks compatible; add
  optional declarative rows, toggles, dropdowns and sliders mapped internally
  to `Runtime/OnlineUi/OnlineUiElementModel.cs`.
