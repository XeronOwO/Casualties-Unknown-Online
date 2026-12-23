# Riding HUD: a direct way to get down

## What the player does

While riding on a teammate, the local player continues moving and needs to get down without aiming at or opening a menu on the carrier. The carrier has no stop-riding control for someone else's rider state.

## What it is

A local one-line action HUD on the game's canvas. It names the current carrier and calls the existing guarded `DropCarried` path for the local rider.

## Parts and states

- It is shown only while the local player is in-world and has a current carrier relation.
- It offers one direct get-down action. The action rechecks the relation before invoking it, so a stale click cannot drop a different or ended relation.
- It disappears when the ride ends or the local player leaves the world.
- A CUO modal window or command console and the game's own keyboard/text input hide it temporarily. It returns only if the ride is still active.
- The action remains available while riding because it is the direct exit from a state that otherwise changes the rider's normal movement and interaction.

## Refusals

No separate refusal is shown. The control is absent when no ride relation exists. If the relation ends between rendering and clicking, the current-relation guard performs no second stop action.

## Who judges

Visibility is local to the rider. `DropCarried` and the existing player-interaction authority judge the shared carried relation and apply the stop through the existing path.

## What travels

The carried relation and its stop continue through the current player-interaction replication. HUD visibility and pointer position remain local.

## What the player sees and hears

The rider sees a single contextual stop button at the bottom centre. The carrier does not see that button for the rider. The button is absent outside the riding state.

## Records

- [Surface composition rules](../cross-cutting/surface-composition.md)
- [Player-page information boundary](../../backlog/in-progress/player-page-information-only.md)
- [Rider stop action acceptance](../../backlog/in-progress/player-page-information-only.md)

## Gaps

The existing paired frame evidence is 1280×770. Long carrier names, narrower layouts and all UI-scale settings remain to be checked. During a native text-entry state, the HUD is intentionally hidden and relies on that foreground surface being closed before the rider needs the action again.
