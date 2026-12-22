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
four paired route combinations still need live acceptance and per-client frame
review. Held/worn custody and the disconnect, reconnect and host-assignment
edges also remain open, so this ticket stays in progress.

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
| Only host carries/wears the scarf | machine + visual | Host alone plays Merc; guest plays the normal story. The host barrier waits for both before the group advances. |
| Only guest carries/wears the scarf | machine + visual | Guest alone plays Merc; host plays the normal story. The host barrier waits for both before the group advances. |
| No player has the scarf | machine + visual | Both use the normal story and advance together. |
| Both players qualify | machine + visual | Each qualifying identity receives the Merc story; neither player's route is inferred from the other. The barrier waits for all. |
| Story isolation and barrier | machine + visual | Completing either route does not mutate, interrupt or skip another route. No player enters the next layer before the existing party story barrier releases. |
| Spectator transition | machine + visual | After all stories complete, the Merc-route player follows the group into the next layer as an observer; no playable duplicate or remote entity for that player appears. |
| Custody and lifecycle edges | machine | Test held and worn scarf, dropped/transferred scarf before the route decision, simultaneous exits, disconnect and reconnect during playback, host/guest role swap, and Continue. No player is stranded or assigned another identity's ending. |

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
`dotnet format --verify-no-changes`. These are automated results. Live host and
guest acceptance, visual review, worn-item qualification, custody changes
before the decision, disconnect/reconnect and host assignment reversal remain
unverified.
