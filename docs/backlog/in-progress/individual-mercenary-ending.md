# Individual mercenary ending and spectator rejoin

- Status: In progress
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

The acceptance fixture carried each granted scarf in a body inventory slot. It
did not separately equip the scarf as worn gear. Transfer or drop before the
route decision, simultaneous exits, disconnect or reconnect during playback,
host-assignment reversal, and live Continue remain open. Warning counts and the
item-custody readings from the acceptance run are recorded in its evidence
record and still need follow-up under the relevant custody and command work.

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
| Only host carries/wears the scarf | machine + visual | **Pass for a carried scarf.** Host alone plays Merc and guest plays the normal story. The guest waits at the shared barrier until the host confirms the Merc receipt. Rechecked on the current artifact in the [2026-12-23 follow-up](../../evidence/acceptance/individual-mercenary-ending-20261222.md#follow-up-2026-12-23). |
| Only guest carries/wears the scarf | machine + visual | **Pass for a carried scarf on the 2026-12-22 artifact.** Guest alone plays Merc and host plays the normal story. The host waits at the shared barrier until the guest confirms the Merc receipt. This assignment has not been rerun on the 2026-12-23 artifact. Evidence: [paired acceptance, 2026-12-22](../../evidence/acceptance/individual-mercenary-ending-20261222.md). |
| No player has the scarf | machine + visual | **Pass.** Both use the normal story and arrive together at depth 11. Evidence: [paired acceptance, 2026-12-22](../../evidence/acceptance/individual-mercenary-ending-20261222.md). |
| Both players qualify | machine + visual | **Pass for two carried scarves.** Each client receives and confirms its own Merc receipt. Both arrive at depth 11 as observers. Rechecked on the current artifact in the [2026-12-23 follow-up](../../evidence/acceptance/individual-mercenary-ending-20261222.md#follow-up-2026-12-23). |
| Story isolation and barrier | machine + visual | **Pass for the 2026-12-22 host/guest assignments, and rechecked for host-only and dual-Merc routes on 2026-12-23.** The normal-route client stays at depth 10 with `waitingForParty=true` until the Merc receipt completes. A dual-Merc run confirmed the settled shared destination, but did not measure a frame-synchronous transition bound. Evidence: [paired acceptance and follow-up](../../evidence/acceptance/individual-mercenary-ending-20261222.md). |
| Spectator transition | machine + visual | **Pass for host-only and dual-Merc carried-scarf cases on the current artifact.** After each layer settled, the probe read `StoryPlayback._mercObserver=true`, `departed=true`, hidden body renderers and disabled body physics. Guest-only remains on the earlier artifact. Evidence: [2026-12-23 follow-up](../../evidence/acceptance/individual-mercenary-ending-20261222.md#follow-up-2026-12-23). |
| Custody and lifecycle edges | machine | **Partial.** Carried scarves were tested. Separately worn scarves, scarf transfer or drop before the decision, simultaneous exits, disconnect and reconnect during playback, host/guest role swap, and live Continue remain unverified. |

## Design

Read [world generation and layers](../../design/game/worldgen-and-layers.md) (`docs/design/game/worldgen-and-layers.md`) for the current shared route decision and layer-10 exit. Read [layer advance](../../design/mechanics/layer-advance.md) (`docs/design/mechanics/layer-advance.md`) for the host-authoritative transition and existing party barrier that both stories must reuse.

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

## Verification

The source now commits and replicates the sorted per-player route set, preserves
it through layer advance and Continue, selects each local story by Steam ID,
holds normal-route descent at the shared story barrier and hides Merc-route
players as lab observers. Automated coverage includes host/guest replication,
route-set immutability, shared advance, save/Continue, held and contained scarf
qualification, all route combinations in story tests, and the barrier.

The current source passed a full solution build with 0 warnings and 0 errors,
900/900 normative tests, 7,976/7,976 functional tests and
`dotnet format --verify-no-changes`. The paired route acceptance and sampled
per-client visual review are recorded in
[`individual-mercenary-ending-20261222.md`](../../evidence/acceptance/individual-mercenary-ending-20261222.md).
The run had warnings but no errors. Worn-item qualification, custody changes
before the decision, simultaneous exit timing, disconnect or reconnect during
playback, host assignment reversal and a live Continue remain unverified.

On 2026-12-23, a clean `ending-identities` run on artifact
`0.1.0+b7c57cfbc109667db9c30ab801faf02257e09394` passed after the acceptance
probe was corrected to read the actual local observer flag. The suite built
with no warnings or errors. The case reported 7 host warnings and 11 guest
warnings with no case errors. Guest Steam initialization errors appeared in
the sandbox startup logs before the case window. The IP-direct case passed, but
this run provides no Steam interoperability evidence. See the follow-up record
for the measured startup-log boundary and remaining route and lifecycle gaps.
