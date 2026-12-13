# Drag cue: the displayed backpack and its owner

## What the player does

Drag a local item over a teammate. With their backpack visible, point at the centre to use or wear the item,
or at a slot to give it. Moving off both targets keeps the game's world release.

## What it is

An action and a name beside the cursor, not a second radial menu. `PlayerCamera.cs:1876-1881,1957-1982`
in the 1.0.2 assembly resets the centre each frame, tests the radius and paints `dragheretouse` or
`dragheretowear`. CUO reads those same dimensions and the game's pointer after the native hover pass.

## Rules and states

- The operator's own ring, trading, crafting, local container or wound panel takes priority. No cue for a
  remote proxy in hand, a released bind, a closed pack or an unnamed target ID. A modal hides the label.
- `DragGiveTargetResolver.Resolve` checks the same native hits as the release, before the centre. A slot
  shows `cue.give_to`; a container shows `cue.store_for`. An ordinary item in an open remote container
  points to that container, as does its background. While the pointer is over a slot or the container is
  open, a body behind it cannot switch the displayed owner. The label uses the member name or `player-{id:X}`.
- A carried item aimed at an occupied or incompatible body slot shows `cue.find_free_slot`. The receiver
  looks for another compatible slot. A ground pickup has no such fallback: `cue.occupied` or `cue.hand_only`
  explains why the requested slot cannot take it. None of these hits animates a landing in that slot.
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
`cue.cannot_store` covers an overloaded or incompatible
container, a loaded source bag or a nested destination (`Container.cs:128-153`). A wound-view action uses
`cue.medical`. Other unsupported centre drops, including native `blockItemUsage` (`PlayerCamera.cs:1796`),
use `cue.unavailable`. A slot or a blocked centre suppresses the native invitation to use the item locally.
`cue.unreachable` comes from the silent `DoPickupCheck` (`Body.cs:1435-1463`); release reruns that check with
the game's own obstruction line and distance alerts enabled. Separately, `cue.out_of_sight` means an obstacle
blocks the operator's view of the displayed player. A give checks the recipient, not the owner of the source item.

## Who judges

The operator previews the local gesture and repeats the checks on release. Only the displayed inventory
is available locally. The host checks custody and access; the receiving player checks the actual destination.

## What travels

Nothing on hover. Release still uses the [give and take](../mechanics/give-and-take.md) or
[item use](../mechanics/item-use.md) path.

## What the player sees and hears

The main canvas supplies the row font, frame and dark fill. The one-line label flips at the edges,
ellipsizes long names, accepts no markup and never intercepts the drag. A sent request keeps the native
click. Local refusals and failed sends do not produce a success click or a slot animation. Dispatch does not
guarantee the receiver has space.

## Records

The [gesture ruling](../../backlog/done/give-gesture-own-ui-and-center-use.md) says “the detection
range only chooses whose backpack is displayed”. The [earlier cue](../../backlog/done/cross-player-drag-use-feedback.md)
required “the cue label names the teammate”. Action-specific previews replace its generic wording.
`DragUseCuePolicyTests` covers the action matrix and positioning; `DragUseCueGateTests` checks the wiring.

## Gaps

Check both clients with overlapping players, a read-only pack, a long nickname and a pointer near each
screen edge. Compare the container background with one of its contents, a full bag and a panel refreshed
between hover and release, including two same-model bags trading slots. Earlier live evidence predates the action labels and the non-interactive frame.
