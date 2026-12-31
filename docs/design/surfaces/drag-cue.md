# Drag cue: the displayed backpack and its owner

## What the player does

Hold the item interaction button on a carried item, a bag's contents, a teammate's
item or an item on the ground. Rest over a teammate until the outline fills. Keep
holding and choose the backpack on the left or medical chart on the right.
In the backpack, release at the centre to use or wear the item, over a container
to store it or over a slot to give it. The cue names the action and recipient.
A replacement warns that the old item will land on the ground. In the chart,
release over the intended limb to treat it.

## What it is

An action and a name beside the cursor. `PlayerCamera.cs:1876-1881,1957-1982`
in the 1.0.2 assembly resets the centre each frame, tests the radius and paints `dragheretouse` or
`dragheretowear`. CUO reads those same dimensions and the game's pointer after the native hover pass.

## Rules and states

- **Opening.** Hold over the same body for 0.25 seconds within three scaled pointer
  units of the initial position. Passing across the body resets this timer even on
  a slow pass. The wheel starts neutral. After leaving the centre, hold over one
  enabled segment for 0.18 seconds. A partial rim shows the hold. The shape and
  hit test share radii 40 and 118 and leave a seam between the two halves.
- **Overlapping your own body.** If the pointer would open your inventory
  while resting on a teammate, the closer centre wins. Aim at your character's
  centre for your inventory, or at the teammate's visible centre for the wheel.
  A tie leaves the teammate available. Opening your inventory explicitly keeps
  the drag local. This [overlap rule](../../backlog/done/teammate-item-interactions.md#overlapping-teammates)
  applies only before the wheel appears.
- **Choosing a player.** The wheel lists the players under the original pointer.
  A white mark identifies the current target when several bodies overlap. Only
  then show the scroll hint. Scroll to cycle, or rest over a name to select it.
  A scroll cancels pending activation until the pointer leaves that row or segment.
  Use the [member menu](member-menu.md) numbering convention. Suppress duplicate
  overhead labels and the item tooltip while choosing.
- **Leaving.** Move away to dismiss the wheel and continue the drag. Release on
  the wheel to cancel without spending or dropping the item. Losing the target
  or closing a chart cannot redirect a release to the local body.
- **Stable directions.** Every panel on a selection wheel has a fixed direction and arc.
  Preserve the layout when the item, player, state or rules change. Dim an unavailable
  segment in place, show the reason and keep it inert. Apply this rule to future segments.
  Never compact the remaining choices or substitute an item action. Players learn one
  direction for each destination. Check the same pointer coordinates across states.

- [DragTargetIndicator](../../../src/CasualtiesUnknownOnline.GameAdapter/DragTargetIndicator.cs) uses the native
  outline once per frame, on the selected character only. [DragOpenHover](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/DragOpenHover.cs)
  restarts on a new target. A brief pass, leaving the body or losing reach clears the preview. Moving to a
  displayed slot keeps the recipient until the player deliberately opens a different pack.
- Trading, crafting, local container and wound panels take priority over a give. A released bind or a modal
  hides the cue. When dragging a teammate's item back to the operator's ring, a paired action on a local
  item also gets a preview. An ordinary take uses the native slot display.
- [DragGiveTargetResolver.cs](../../../src/CasualtiesUnknownOnline.GameAdapter/DragGiveTargetResolver.cs)
  checks the inventory hit before the centre. While the pointer is over a slot or the container is open,
  a body behind it cannot switch the displayed owner. The label uses the member name or `player-{id:X}`.
  Long actions and names wrap up to three lines so similar name prefixes stay distinguishable.
- An empty slot shows `cue.give_to`. An ordinary occupied slot shows `cue.replace`. On success the
  recipient drops the old item at their feet and puts the incoming item in the selected slot, even with
  another slot free. The same rule applies when taking into your own ring, where the give cue is hidden.
- A container shows `cue.store_for`. Its open panel background and ordinary contents also target that
  container. Holding `expanddesc` over a bag shows `cue.move_contents` when at least one child fits.
  `cue.load_battery`, `cue.unload_battery`, `cue.combine_items`, `cue.quick_pour` and `cue.choose_pour`
  take priority over replacement in either direction. Only the operator's input selects the pour mode.
  An unsupported interaction shows `cue.unavailable` and leaves the target in place.
- Only two direct slots on the same character qualify for `SwapSlots`. The check in the 1.0.2 game is
  `this.body.HoldingItem(invButton.slot) && this.body.HoldingItem(this.dragItem)` (`PlayerCamera.cs:1767-1783`).
  `Body.cs:1380-1422` checks each slot's direct child, excluding a bag's contents and items on the ground.
- Unlike the local pack, the remote ring follows its owner while space permits. At an edge the anchor keeps
  the outer `InvButton.cs:37-38` hit radius (`num <= 281f`) plus eight UI units inside the viewport. An axis
  too small for that diameter centres the ring. `HandleTradeMenu` retains control during actual trade only
  while the remote ring opens or shrinks.
- Inside the open circle `DragUseCuePolicy.Center` uses the inventory classifier: `cue.feed`, `cue.drink`,
  `cue.wear_on` or `cue.draw_blood`. An empty bag can still be used for a draw. Hover never measures a dose.

## Refusals it expresses

`cue.read_only` takes precedence over `cue.unbound` (missing identity, stale owner or ambiguous destination).
The open panel also shows `cue.unbound` while its bag changes slots. A matching icon cannot substitute for
the original bag: the panel follows the same instance or closes if it has left the displayed inventory.
`cue.cannot_hold` covers a wearable that cannot be held. `cue.hand_only` means the chosen slot is not a
hand (`PlayerCamera.cs:1762-1766`, `Body.cs:1467-1476`). Both prevent replacement. `cue.cannot_store` covers
an overloaded or incompatible container, a loaded source bag or a nested destination (`Container.cs:128-153`). A wound-view action uses
`cue.medical`. Other unsupported centre drops, including native `blockItemUsage` (`PlayerCamera.cs:1796`),
use `cue.unavailable`. A slot or a blocked centre suppresses the native invitation to use the item locally.
`cue.unreachable` comes from the silent `DoPickupCheck` (`Body.cs:1435-1463`); release reruns that check with
the game's own obstruction line and distance alerts enabled. Separately, `cue.out_of_sight` means an obstacle
blocks the operator's view of the displayed player. A give checks the recipient, not the owner of the source item.

## Who judges

The operator previews the local gesture and repeats the checks on release. Only the displayed inventory
is available locally. The host checks custody and access; the receiving player checks the actual destination.

## What travels

Hover stays local. On [give or take](../mechanics/give-and-take.md), the release names the exact slot and
the occupant's instance ID, or zero for an empty slot. A changed occupant invalidates the request. A
container hit names only the container. A paired action identifies both items and their owners as described
in the [entry table](../mechanics/remote-inventory-entries.md#what-travels). The centre uses the [item use](../mechanics/item-use.md) path.

## What the player sees and hears

The main canvas supplies the row font, frame and dark fill. The one-line label flips at the edges,
ellipsizes long names, accepts no markup and never intercepts the drag. A sent request keeps the native
click. Local refusals and failed sends do not produce a success click or a slot animation. A sent request
still needs the receiving body's approval before the item can displace anything.

## Records

The [gesture ruling](../../backlog/done/give-gesture-own-ui-and-center-use.md) says “the detection
range only chooses whose backpack is displayed”. The [earlier cue](../../backlog/done/cross-player-drag-use-feedback.md)
required “the cue label names the teammate”. Action-specific previews replace its generic wording.
`DragUseCuePolicyTests` covers the action matrix and positioning. `DragUseCueGateTests` checks the wiring.
[RemoteSlotPickupTests.cs](../../../tests/CasualtiesUnknownOnline.Tests/Items/RemoteSlotPickupTests.cs)
specifies `OccupiedSlotRespectsNativeItemRestrictions` and `AChoiceOfItemInteractionNeverReplacesTheTarget`.

## Gaps

Check both clients with overlapping players, a read-only pack, a long nickname and a pointer near each
screen edge. Compare the container background with one of its contents, a full bag and a panel refreshed
between hover and release, including two same-model bags trading slots. Check the replacement warning on
carried and ground items with both a full ring and another slot free. Verify that hand-only items and
priority interactions never preview a replacement on an incompatible slot.
