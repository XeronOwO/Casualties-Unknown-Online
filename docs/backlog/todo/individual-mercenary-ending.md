# Individual mercenary ending and spectator rejoin

- Status: Todo
- Priority: High
- Source: User design changes and clarification, 2026-12-21

## Current behavior

The surface route is currently selected from party-wide scarf custody: if any
eligible player has the mercenary scarf, the host commits Merc for the run and
all players follow that shared choice. Local design notes identify held or worn
scarves and direct contents as eligible. This makes a player's ending depend on
another player's inventory.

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

- Replace the shared run ending as the player's route with a decision bound to
  stable player identity and the relevant world generation; never use a display
  name as identity.
- Reuse the existing host-authoritative story completion barrier for both
  routes. Do not add an asynchronous side-story progression path.
- Keep each local story playback independent from the other route's native
  scene/body objects, while preserving one party advance after the barrier.
- Define the route decision point and scarf custody semantics in tests before
  changing the current party-wide behavior.
- Extend the existing ending and story acceptance cases instead of relying on
  a single two-player ordering.

## Verification

Not started.
