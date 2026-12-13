# Drag cue: the displayed backpack and its owner

## What the player does

Drag a local item over a teammate. With their backpack visible, point at the centre to use or wear the item,
or at a slot to give it. Moving off both targets keeps the game's world release.

## What it is

An action and a name beside the cursor, not a second radial menu. `PlayerCamera.cs:1876-1881,1957-1982`
in the 1.0.2 assembly resets the centre each frame, tests the radius and paints `dragheretouse` or
`dragheretowear`. CUO reads those same dimensions and the game's pointer after the native hover pass.

## Rules and states

- The operator's own ring, trading, crafting, open container or wound panel takes priority. No cue for a
  remote proxy in hand, a released bind, a closed pack or an unnamed target ID. A modal hides the label.
- `DragGiveTargetResolver.Resolve` checks the same native hits as the release, before the centre. A slot
  shows `cue.give_to`; a container shows `cue.store_for`. Body overlap determines which pack is displayed,
  not which player receives a release. The displayed owner supplies the member name or `player-{id:X}`.
- Unlike the local pack, the remote ring follows its owner while space permits. At an edge the anchor keeps
  the outer `InvButton.cs:37-38` hit radius (`num <= 281f`) plus eight UI units inside the viewport. An axis
  too small for that diameter centres the ring. `HandleTradeMenu` retains control during actual trade only
  while the remote ring opens or shrinks.
- Inside the open circle `DragUseCuePolicy.Center` uses the inventory classifier: `cue.feed`, `cue.drink`,
  `cue.wear_on` or `cue.draw_blood`. An empty bag can still be used for a draw. Hover never measures a dose.

## Refusals it expresses

`cue.read_only` takes precedence over `cue.unbound` (identity not available). A wound-view action uses
`cue.medical`, not an inventory-use promise. Other unsupported centre drops use `cue.unavailable`.
On a blocked centre the native highlight and local-use invitation are suppressed for this frame.

## Who judges

The operator previews the local gesture. The host checks custody and authority on release. The preview
does not promise room in a bag, treatment success or particular effects on the recipient's body.

## What travels

Nothing on hover. Release still uses the [give and take](../mechanics/give-and-take.md) or
[item use](../mechanics/item-use.md) path.

## What the player sees and hears

The main canvas supplies the row font, frame and dark fill. The one-line label flips at the edges,
ellipsizes long names, accepts no markup and never intercepts the drag. The release keeps its native click.

## Records

The [gesture ruling](../../backlog/done/give-gesture-own-ui-and-center-use.md) says “the detection
range only chooses whose backpack is displayed”. The [earlier cue](../../backlog/done/cross-player-drag-use-feedback.md)
required “the cue label names the teammate”. Action-specific previews replace its generic wording.
`DragUseCuePolicyTests` covers the action matrix and positioning; `DragUseCueGateTests` checks the wiring.

## Gaps

Check both clients with overlapping players, a read-only pack, a long nickname and a pointer near each
screen edge. Earlier live evidence predates the action labels and the non-interactive frame.
