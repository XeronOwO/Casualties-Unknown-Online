# The game's world objects (1.0)

Cited from the 1.0 decompile (`reversing/release-1.0/Assembly-CSharp/`).

## Buildings are entities with health

`BuildingEntity` is the base every placed building carries: a health value with a setter, a display name and the
break particle (`BuildingEntity.cs:7-67`). Its `health` is the number the world's building entity table stores and the
number the interaction paths read; a building at health 0 is destroyed (the openable marks itself destroyed exactly that
way, `Openable.cs:12`).

## Openables: two kinds, two gates

`Openable.OnUse` (`Openable.cs:8`) is the whole interaction:

- A **lock** checks the player's carried `lockpickingkit` (`Openable.cs:24-25`) and starts `LockpingMinigame` with a
  precision that scales with the run setting `lockpickprecision` (`:30`); completing it sets the building's health to 0
  (`:12`), i.e. the container is "opened" by being destroyed.
- An **instant open** bypasses the minigame (`instantOpen`, `:34`); a keypad openable (`isKeypad`, `:37`) is the
  keypad path instead.

The census of 1.0's prefabs (230 openables in five container prefabs — medcrate, dropcapsule, containercrate, foodbox,
lifepodchest) means "openable" is a container property, not a door.

## Containers are item-side

A `Container` is a component on an item, not a separate object: it counts its items (`Container.cs:11`), caches the
item component (`:26`) and keeps a per-item weight cap (`:31`). Loading and unloading go through the container's own
methods; `ContainerUnloader` is the automatic path. A carried container's contents are part of the item's state, which is
why the save and the clone renderer both treat children specially.

## Traders

`TraderScript` is the trader's own object: a reputation value (`:22`), a hostile flag (`:32`), per-item preferences
(wants-trade / indifferent / wants-keep) that colour items in the trade UI (`:41-51`), a value multiplier (`:59`) and the
open action (`:65`). An offer's price uses its value, its preference multiplier, the trader's reputation and any free-stock
or dressing allowance.

In 1.0.2, the native trader registers as the current trader on each render within 6 units when friendly and above 200
building health (`reversing/release-1.0.2/Assembly-CSharp/TraderScript.cs:275-295`). The camera closes the panel
when it loses the current trader or receives the close action (`PlayerCamera.cs:1495-1500` and `:2930-2975`).
The current trader and menu belong to the local camera. The host shares the trader's reputation, credit and stock.

Each native purchase button retains the offer it was built from (`PlayerCamera.cs:2858-2861`). During a CUO session,
that exact offer must still be in the trader's stock when clicked. A native decline for insufficient credit leaves the
stock and credit intact and lowers reputation by two (`TraderScript.cs:815-825`). CUO reports that outcome as
`PurchaseDeclined`. The host can apply the reputation change even when its credit is already high enough to buy the
item. A completed native sale produces a separate `Purchase` report.

The host matches the purchased listing by item type, value, preference and bought flag, then computes the native
price from that listing. A sale removes exactly one matching offer. Native auto-pickup still decides whether the
product is carried, packed or left on the ground. The purchase hook keeps the object passed into auto-pickup so the
buyer's receipt can retire that exact product on refusal. The receipt identifies one purchase and goes to its buyer.
Retrying a report returns the same outcome for that buyer within the session.

Two boxed IP clients on game build `26666273` and CUO Debug `ce5791ce4` reproduced both issues. With guest credit
staged at 0 and host credit at 60, the guest clicked the native kneepads button and its item count stayed at 4. The
host applied a purchase, reduced credit from 60 to 51 and removed one of 17 offers. In the same session, invoking
a native climbing claws button after replacing its captured offer produced one extra item while the guest stock count
stayed at 16. The probe staged the distance and credit, and replaced one offer to exercise refresh ordering.

### Release 1.0.2 trade verification

On Debug `a3a675dd4` and game build `26666273`, the guest's rendered trader opened at about 2.7 units and the host's
menu stayed closed. Calling the native close action cleared the guest's rows. Moving the guest's body beyond 12 units
closed the panel and cleared the rows again, and the guest reopened it on returning. Captured frames show the native
stock and inventory panel before the move and the regular inventory ring after the panel closed.

The same session staged host credit 60 and guest credit 0. The native trowel button declined at price 14. The guest
kept four items, both clients converged to 16 offers and credit 60, and reputation fell by two. Invoking a button whose
offer was replaced kept the same counts and credit. Clicking the current trowel button added one guest item, removed one
offer, and left 46 credit on both clients. Run `trade-overlay-fixed-20261130-02` took 42.6 s through cleanup and included
the registered `trader` case. The case and inter-case log windows recorded zero errors in the report.

### Three-client purchase reproduction

On Debug `ed2465bde`, the host's two offers for a trowel had native prices of 7 and 30. Buying the second offer on
the first guest spent 30 locally, but the host spent 7 and kept the offer priced at 30. The same guest then bought
the last available offer. After the host refused the second guest's stale copy of that offer, the first guest lost
its already purchased trowel. A separate refusal with the second guest's inventory full left the resulting trowel
on the ground. The probe staged the offers, credit, stale copy and filled slots, then invoked the native buy buttons.

### Three-client purchase verification

Three boxed IP clients on game build `26666273` and Debug `9ebe38db6` reran the same native buy paths. The
buyer and host agreed on the selected price of 30 and kept the distinct offer priced at 7. The second buyer's stale offer
produced a refusal receipt only on that buyer. Its provisional trowel disappeared and the first buyer kept both
confirmed trowels. With no empty slot or fitting container, the refused ground item `35044130044` moved to
`Terminal` in the host's table and disappeared from all three scenes. An accepted full-inventory purchase left
trowel `39339097340` on the ground. The host recorded that ID as `World` and both peers saw it.

Run `trade-purchase-edges-fixed-20261130-04` took 87.0 s through cleanup. It included `trader` and
`two-member-continue`, with 2/2 passes and zero errors in the registered case and inter-case log windows.
The contention fixture staged a stale offer after the first sale to make the ordering reproducible. The transport
simulation also repeated a purchase report and received the original outcome twice with one stock update.

## Loot pools

`ItemLootPool` builds a category → item-id table once from the whole item registry (`ItemLootPool.cs:10-27`); the
world's loot rolls draw from a category. That makes a loot table's content a function of the item registry, not of a
per-object list.

## What the mod must respect

- An opened lockable is destroyed (`health = 0`), so a restored world must not expect it to exist; a save's world-entity
  rows for consumed lockables are satisfied by their absence.
- A container's contents are the item's own state; a replicated item must carry them.
- The host generates stock from the registry and sends its authoritative stock and trade state to guests.

## Not covered here

- The scavenging tables' numbers and the category list: they come from the item registry's categories; this page maps
  the mechanism.
- The corpse loot path (`CorpseScript`/loot windows) and the shuttle/start-open objects.
