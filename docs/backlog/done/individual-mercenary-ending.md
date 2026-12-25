# Individual mercenary ending and spectator rejoin

- Status: Done
- Priority: High
- Source: User design changes and clarification, 2026-12-21

## Current implementation

The run now stores the host-committed, sorted Steam-ID set of living in-world
players who qualify through a held or worn scarf or its direct contents. The
aggregate run ending is Merc when that set is non-empty. Each client chooses its
own native story from membership in the set. The normal route's descent is held
by the shared story barrier even when the aggregate ending is Merc. On depth 11,
every client preloads the Merc identities as departed before remote rendering;
each Merc-route local body is hidden and non-simulated. The roster is preserved
by the next run baseline and its saved cut.

The first implementation and automated regression coverage are complete. The
four route combinations passed paired live acceptance on build
`0.1.0+86d13049bd28de4fd8abbd98ee38aaff992ce5dd`. The host-only and guest-only
cases both held the normal route at the shared story barrier until the Merc
receipt was confirmed. Merc-route clients arrived at depth 11 with their local
body hidden and unsimulated. Per-client frame review confirms the native
transition, the normal-route wait message and the Merc receipt presentation.
The frame captures are periodic, so a few sampled frames show a mid-fade rather
than a full dialogue page.

The initial fixture used inventory slots. The lifecycle case follows the
same ground item from the host to a guest's wearable slot, then exercises
the shared choice, reconnect and Continue. The camera checks compare the
watched identity, native follow transform and body used by the HUD. See
the [build history](#verification-by-build)
for the build and scenario boundaries.

## Desired behavior

Evaluate the ending for each stable player identity, not for the party or
display name. Only the player carrying or wearing the mercenary scarf takes the
mercenary story; each other player takes the normal story. The user clarified
that both routes play after the eleventh layer, so they do not require separate
asynchronous progression. Reuse the existing host-authoritative barrier that
waits for all relevant players to complete their story before advancing.

During the barrier, no player enters a later layer early. Completion of one
route must not advance, replace, reset or interrupt another player's route,
scene, body or camera. Once all relevant stories finish, the party advances
together. The mercenary-route player then follows the group into the next layer
as an observer: do not create a playable duplicate or show that player's game
entity in the new layer.

The earlier proposal to let other players enter the next layer while a
mercenary story was still playing is superseded and must not be implemented.

## Acceptance

| Case | Evidence | Expected result |
| --- | --- | --- |
| Only host carries/wears the scarf | machine + visual | **Pass for a carried scarf.** Host alone plays Merc and guest plays the normal story. The guest waits at the shared barrier until the host confirms the Merc receipt. Rechecked on December 23. |
| Only guest carries/wears the scarf | machine + visual | **Pass for a carried scarf on the 2026-12-22 artifact.** Guest alone plays Merc and host plays the normal story. The host waits at the shared barrier until the guest confirms the Merc receipt. This assignment has not been rerun on the 2026-12-23 artifact. |
| No player has the scarf | machine + visual | **Pass.** Both use the normal story and arrive together at depth 11. |
| Both players qualify | machine + visual | **Pass for two carried scarves.** Each client receives and confirms its own Merc receipt. Both arrive at depth 11 as observers. Rechecked on December 23. |
| Story isolation and barrier | machine + visual | **Pass for the 2026-12-22 host/guest assignments, and rechecked for host-only and dual-Merc routes on 2026-12-23.** The normal-route client stays at depth 10 with `waitingForParty=true` until the Merc receipt completes. A dual-Merc run confirmed the settled shared destination, but did not measure a frame-synchronous transition bound. |
| Spectator transition | machine + visual | **Pass for host-only and dual-Merc carried-scarf cases on the current artifact.** After each layer settled, the probe read `StoryPlayback._mercObserver=true`, `departed=true`, hidden body renderers and disabled body physics. Guest-only remains on the earlier artifact. |
| Custody and lifecycle edges | machine + visual | **Pass.** The guest wore the same scarf the host dropped. Concurrent exits committed one roster. Rejoining the surface did not interrupt the host. Continue and a lab rejoin both restored the hidden guest and the host camera target. The former guest environment also hosted the two receipt cases. |
| Watch, Stop and leave | machine + visual | **Pass.** Each role followed its partner and returned to its paper. Two completed routes offered the native exit, which returned the pair to the menu. Without a paper, Stop exposed the configured Quick Actions key and Esc. |

## Design

Read [world generation and layers](../../design/game/worldgen-and-layers.md) (`docs/design/game/worldgen-and-layers.md`) for the current shared route decision and layer-10 exit. Read [layer advance](../../design/mechanics/layer-advance.md) (`docs/design/mechanics/layer-advance.md`) for the host-authoritative transition and existing party barrier that both stories must reuse.

### Observer controls and recovery (2026-12-25)

The player has finished their own route and may want to read the paper,
watch a teammate, stop watching or leave while that teammate plays. In
the 2026-12-23 dual-Merc frame the paper offered a teammate who did not
exist. The lab title also covered the paper. The old check for a hidden
body could pass even with a stranded camera.

- On the surface keep the native paper and confirmation. Hold the menu
  action during the shared descent so a second click cannot leave the run.
  The existing party wait message explains the delay.
- At the lab keep the paper readable. Suppress the lab title over the
  observer's paper only. Reuse its existing button to watch an actual
  in-world participant. Stop or lose the target to recover the paper and
  allow another selection. With no target, keep the original menu exit.
  The pause menu remains a separate way to leave.
- A returning observer with no paper enters the existing spectator view
  and follows an available participant once. Do not regenerate a paper
  from new statistics or replay achievements. After Stop, or while alone,
  use Quick Actions to watch again and Esc for the pause menu. Explain
  those actions with the configured interaction key in the existing
  story hint only while idle. The Players page is read-only. Hide the
  hint while Quick Actions is open and world markers over the paper
  after Stop. Repeated updates must respect Stop. Do not change the other player's camera,
  gameplay or title.
- Check a transferred and equipped scarf at the shared decision, competing
  exits, reconnect during playback, the saved identities after Continue,
  camera attachment and Stop on a mixed pair, and a usable exit when both
  players finish. Reuse the four recorded route combinations for the
  unchanged selection rules. Compare both client views with the actual
  camera target and input paths, including a returning client.

## Implementation notes

- At the host's first accepted surface-exit trigger, capture stable Steam IDs
  for living in-world players whose held or worn item tree contains the scarf.
  Resolve custody at that moment. A drop or transfer before it changes the
  route; later custody changes do not rewrite the committed choice.
- Persist that identity set with the current run and generation. The existing
  run-ending field remains the aggregate marker, while playback selects Merc
  only for IDs in the set. An empty set selects the normal story for all.
- Reuse the host-authoritative story completion barrier for both routes. The
  native Merc receipt counts as complete after its sequence returns. The normal
  surface story counts as complete when its intercepted descent request reaches
  the barrier. The host releases one shared descent after all route participants
  finish.
- On the next layer, Merc-route identities enter as observers. Their local body
  is frozen and hidden, and their remote clones and interactions are excluded
  from play. Keep local story playback independent from the other route's native
  scene and camera state.
- Preserve this route set in the run cut so Continue replays the same identities.
  No legacy protocol or save compatibility is in scope for this unreleased
  project.
- Extend ending and story tests plus paired acceptance for every route
  combination, both host assignments, custody changes before the decision, and
  observer behavior after the single shared descent.

## Lifecycle checkpoint (2026-12-25)

The first paired pass on the working tree transferred the same scarf through
the ground, wore it, reached both exits concurrently, preserved the reading
host during a guest rejoin and followed the real host camera target from the
guest paper. Stop returned to the paper. After Continue the saved route,
follow target and disabled physics were correct but a renderer was visible.
The generation hook runs before the second restore pass attaches equipment.
Reapplying the body rules on character restore alone proved insufficient.
The member then received the replicated world checkpoint and first lab
decision. The rig now refreshes at the first lab decision too, without a per-frame
hierarchy walk. The reversed host assignment passed Watch, Stop and
dual exit. The repaired guest passed both Continue and an in-lab rejoin.
Both the visible-renderer and simulated-body checks were false, and
both Watch and Stop worked again. See the linked lifecycle evidence.

## Earlier verification

The source now commits and replicates the sorted per-player route set, preserves
it through layer advance and Continue, selects each local story by Steam ID,
holds normal-route descent at the shared story barrier and hides Merc-route
players as lab observers. Automated coverage includes host/guest replication,
route-set immutability, shared advance, save/Continue, held and contained scarf
qualification, all route combinations in story tests, and the barrier.

The initial implementation passed a full solution build with 0 warnings and 0 errors,
900/900 normative tests, 7,976/7,976 functional tests and
`dotnet format --verify-no-changes`. The paired runs included visual checks on each client.
The run had warnings but no errors. Worn-item qualification, custody changes
before the decision, simultaneous exit timing, disconnect or reconnect during
playback, host assignment reversal and a live Continue were unverified at that stage.

On 2026-12-23, a clean `ending-identities` run on artifact
`0.1.0+b7c57cfbc109667db9c30ab801faf02257e09394` passed after the acceptance
probe was corrected to read the actual local observer flag. The suite built
with no warnings or errors. The case reported 7 host warnings and 11 guest
warnings with no case errors. Guest Steam initialization errors appeared in
the sandbox startup logs before the case window. The IP-direct case passed, but
this run provides no Steam interoperability evidence. The [build history](#verification-by-build) distinguishes the later lifecycle tests.

## Delivery checks, 2026-12-25

The solution built without warnings or errors. All 8,103 functional tests
and 920 normative tests passed. The format verification exited successfully
with the workspace-load warning. After paired verification, native button
state was extracted into `ReceiptMenuButton`, the two camera flags became
one view state and the assertion reads the displayed action text. The
build and automated checks include this refactor. The live cases above
cover the same behavior before that structural change.

## Verification by build

- **2026-12-22, `86d13049b`.** At depth 10, repeat with neither, either and both players carrying a scarf.
  Each client took its own branch. Both qualifying players had to confirm separately. All four pairs reached
  depth 11. Host/guest warnings were 7/7 for `ending` and 10/7 for `ending-identities`. Neither case had errors.
- **2026-12-23, `b7c57cfbc`.** The corrected `ending-identities` probe read the local observer flag.
  The case passed in 80.3 s with 7/11 warnings and zero case errors. This run covered the host-only and
  dual-Merc assignments. Guest-only and neither rely on the December 22 build.
- **2026-12-25, two working builds based on `cabe08d6e`.** Two isolated IP clients verified all 54 files
  on each deployment. The Game Adapter SHA-256 prefixes distinguish the two runs.
  - `2CA95E607B2761AB`. `ending-identities` passed in 118.6 s with 7/8 warnings and zero case errors.
    The observer followed the other player's actual camera target. Stop restored the receipt. With two
    observers neither receipt offered Watch. Using the host's menu action returned both clients to the menu.
  - `86F29FE73EDA390B`. `merc-lifecycle` passed in 87.2 s with 7/4 warnings and zero case errors.
    An earlier check missed a visible attachment by requiring every renderer to be visible. Checking any
    active renderer exposed the restore defect. With the fix, the guest wore the scarf dropped by the host.
    Concurrent exits produced one route per client. The guest rejoined during playback. Continue and
    a later rejoin restored the same observer without visible sprites or simulated rigidbodies. The watched
    ID, camera target and HUD body agreed. Stop and reselection worked through the spectator controls.
    No physical keypress or frame-synchronous transition bound was tested.
