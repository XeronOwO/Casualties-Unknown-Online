# The game's world objects (1.0)

The base object map uses the 1.0 decompile. Release changes below name their own source revision.

## Buildings are entities with health

`BuildingEntity` is the base every placed building carries: a health value with a setter, a display name and the
break particle (`BuildingEntity.cs:7-67`). Its `health` is the number the world's building entity table stores and the
number the interaction paths read; a building at health 0 is destroyed (the openable marks itself destroyed exactly that
way, `Openable.cs:12`).

## Openables on build 27388784

`Openable.OnUse` chooses between three paths. Each successful path sets the building's health to zero.

- `instantOpen` writes immediately (`Openable.cs:10-13`).
- `isKeypad` uses the container's code (`Openable.cs:15-22`, `KeypadMinigame.cs:138`).
  Each native `CheckCasts` play also produces one live `KeypadPressed` cue for the other players.
  This is a shared game puzzle: a teammate may recognize a digit by ear. The operator keeps the
  original UI sound. Other listeners hear the matching tone at the capsule, including `beep0`
  when clearing an empty display. A tone does not open the capsule and is never restored on join.
- The lock checks for a carried `lockpickingkit` and passes it only at INT 10 or higher. The run setting
  `lockpickprecision` scales the precision (`Openable.cs:24-30`). The native hand must complete the turn
  (`LockpingMinigame.cs:120-130`). A partial turn leaves the crate intact.

The setter calls `BuildingEntity.CheckDamage` synchronously. Its random, guaranteed and unconditional
drops have their final condition and motion when the setter returns, before the next `Item.Start`.

`GeyserScript.Update` shakes the parent during a rumble, then picks a vertical offset from 0 to 9
on each active frame. The native fluid array can end before the selected row at the top of the layer.

The census of 1.0's prefabs (230 openables in five container prefabs — medcrate, dropcapsule, containercrate, foodbox,
lifepodchest) means "openable" is a container property, not a door.

## Containers are item-side

A `Container` is a component on an item, not a separate object: it counts its items (`Container.cs:11`), caches the
item component (`:26`) and keeps a per-item weight cap (`:31`). Loading and unloading go through the container's own
methods; `ContainerUnloader` is the automatic path. A carried container's contents are part of the item's state, which is
why the save and the clone renderer both treat children specially.

## Traders

On build 27388784, a friendly trader can fall below 200 health without first becoming hostile.
The native living hostility branch is the only one that clears `cantHit` (`TraderScript.cs:342-387`).
At the one-time death call to `DropInventory`, both endpoints clear that protection. Only the host
rolls the stock. The remaining health belongs to the destructible corpse; the ordinary final hit
still runs the building destruction and animal death paths.

`TraderScript` is the trader's own object: a reputation value (`:22`), a hostile flag (`:32`), per-item preferences
(wants-trade / indifferent / wants-keep) that colour items in the trade UI (`:41-51`), a value multiplier (`:59`) and the
open action (`:65`). An offer's price uses its value, its preference multiplier, the trader's reputation and any free-stock
or dressing allowance.

In 1.0.2, the native trader registers as the current trader on each render within 6 units when friendly and above 200
building health (`reversing/release-1.0.2/Assembly-CSharp/TraderScript.cs:275-295`). The camera closes the panel
when it loses the current trader or receives the close action (`PlayerCamera.cs:1495-1500` and `:2930-2975`).
The current trader and menu belong to the local camera. The host shares the trader's reputation, credit and stock.
The open panel retains its merchant through missed render callbacks and overlapping candidates.
Leaving reach, death or hostility closes it. Use the same item template resolver for the native stock rows and
the delivered goods. The bar represents reputation out of 200. Unspent credit and lifetime sales are separate.

A guest threat lowers the acting player's happiness and increases trauma immediately. The host rolls the response
once, including the gun and both character modifiers. Replies use the merchant's assigned speaker, which may be
on a child object. While only a visitor is nearby, the host continues the native low-reputation escalation within
12 units at five points per game second. Additional visitors do not multiply that rate.

Each native purchase button retains the offer it was built from (`PlayerCamera.cs:2858-2861`). During a CUO session,
that exact offer must still be in the trader's stock when clicked. A native decline for insufficient credit leaves the
stock and credit intact and lowers reputation by two (`TraderScript.cs:815-825`). CUO reports that outcome as
`PurchaseDeclined` with the exact offer and a purchase ID. The host applies the penalty once to a valid offer,
even if the shared balance has since increased. Retries receive the same refusal without a second penalty. An affordable guest click sends a `Purchase` request before creating an item.

The host matches a requested listing by item type, value, preference and bought flag, and checks the quoted price
against its native price. It registers the product on the ground before charging the shared credit and removing one
offer. The buyer receives the product ID and uses native auto-pickup when still in range. If the buyer disconnects
before pickup, the product remains an ordinary world item. Retrying a request uses the same purchase ID and receives
the original result within the session.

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

Three boxed IP clients on game build `26666273` and Debug `9ebe38db6` reran the earlier optimistic buy paths. The
buyer and host agreed on the selected price of 30 and kept the distinct offer priced at 7. The second buyer's stale offer
produced a refusal receipt only on that buyer. Its provisional trowel disappeared and the first buyer kept both
confirmed trowels. With no empty slot or fitting container, the refused ground item `35044130044` moved to
`Terminal` in the host's table and disappeared from all three scenes. An accepted full-inventory purchase left
trowel `39339097340` on the ground. The host recorded that ID as `World` and both peers saw it.

Run `trade-purchase-edges-fixed-20261130-04` took 87.0 s through cleanup. It included `trader` and
`two-member-continue`, with 2/2 passes and zero errors in the registered case and inter-case log windows.
The contention fixture staged a stale offer after the first sale to make the ordering reproducible. The transport
simulation also repeated a purchase report and received the original outcome twice with one stock update.

### Purchase delivery across reconnect

Two boxed IP clients on Debug `1e81331ab` dropped the upstream purchase once. The host still listed the offer
with 60 credit, but its kernel recorded trowel `34796132541` as carried and the buyer recovered the same item after
reconnecting. This exposed the separation between the native optimistic item path and the host's trade verdict.

On Debug `bcdf6f07f` and game build `26666273`, a normal guest purchase landed item `1537598291969` in its
inventory and retained the native 299 s bought marker. Dropping the upstream request and rejoining preserved
the host's offer and all 60 credit. Dropping the buyer receipt instead left accepted item `1541893259265`
in the host's world ledger. The returning guest saw the same ground item, the host showed 30 credit and an
empty stock, and the next committed cut contained exactly one `World` row for that ID in `items.json`.
The fixture staged stock, credit and position, dropped the selected message family, and exercised the native buy
button and the CUO leave/join UI. The host stayed up while the guest rejoined.

Restoring the receive path while the buyer stayed connected delivered the original receipt on retry. World item
`1546188226561` moved to the buyer's inventory and the host logged one sale for that purchase. The focused run
`trade-receipt-loss-fixed-20261130-03` took 86.1 s through cleanup and passed its registered `trader` case.
The same build passed the `give-item`, `trader` and `save-continue` cases in a separate 87.5 s suite run.

Three boxed clients repeated the staged contention and full-inventory paths on the same build in 83.2 s. The
host deducted the selected 30-credit offer and kept the distinct 7-credit offer. The second buyer received a
refusal with no product ID, and the first buyer kept item `1739461754881` in its container. The accepted
full-inventory purchase `1743756722177` stayed on the ground in all three scenes. The registered `trader` and
`two-member-continue` cases passed.

### Trader stock across Continue

On Debug `8773ce86d` and game build `26666273`, a guest paid 30 out of 60 credit for a trowel.
Item `1533303324673` returned on the ground on both boxed clients after the host left to menu and
clicked Continue. Both traders displayed new inventory and 0 credit. The archive carried the item
and had no trader rows.

Mid-run cuts now save stock and interaction state by the trader's generated position. Host restore
and guest adoption use that position when matching the enemy roster. The guest matches the specific
native trader prefab, and a recreated copy takes the host's spawn position as its trade identity.
After the first greeting, the host keeps the current stock and reputation when another greeting
report arrives.

On Debug `7c426ea1e` and game build `26666273`, `trade-continue-fixed-20261130-04` passed the
registered `trader` case and the moved-trader probe in 64.8 s through cleanup on two boxed IP clients.
The fixture supplied two offers and staged the trader's destination 7.5 units from its spawn point.
The guest used the native trade button, paid 30 credit and left item `1524713390081` on the ground
with a full inventory. The menu cut recorded that item once and carried 14 trader rows. The host
restored all 14, and each client reused all 41 enemy bodies with zero surplus.

Both clients found the same trader at the destination with 30 credit, reputation 107, the single
remaining offer, and the saved greeting, hug, dressing and haggle fields. The original bought item
survived on the ground. Buying the remaining offer after Continue charged 7 credit and delivered
distinct item `1529008357377` to the guest's bag. Both clients showed empty stock, 23 credit and
the native purchase reputation of 114.

The same build passed `give-item`, `trader`, `save-continue` and `two-member-continue` on three
boxed clients. The registered slice took 131.2 s, with 56 host warnings and 44 member warnings
in the case windows and zero logged errors.

## Ground items touching lava in 1.0.2

`LiquidAffect.cs:59-94` runs the lava branch for native liquid type 6. A ground item with
`ItemInfo.secret` keeps its world object. The host runs the native item contact, and the
authoritative item location controls what a guest sees.

On Debug `8bdad1345` and game build `26666273`, both boxed IP clients initially saw a trowel
(`1503238553601`) and a regeneration chip (`1507533520897`) in the same dry cell. The fixture
held both ground items in place and set that cell to lava. The host's native contact marked the
chip as wet and kept it in the world. The trowel moved to `Terminal`. The guest also removed
the trowel and retained the same chip. The guest's sampled fluid cell was dry, so this probe
establishes item custody on both clients and contact on the host.

On build `27388784`, a guest may start simulating a ground item before its first
`Item.Update` disables a distant chunk. In a ninth-layer Continue, alcohol and popcorn
fell two cells into lava on the guest while the host still had both in dry cells.
`LiquidAffectPatches` excludes a guest's standalone copy from the destructive contact
in `LiquidAffect.FixedUpdate` (`LiquidAffect.cs:86-94`), including cryogenic activation.
Secret items keep their native contact. The host still simulates damage and destruction.
When the host is not simulating a chunk, `ItemPositionAuthority` sends rest instead of
the velocity Unity retains for later use. Resuming the chunk restores live motion.

## Horizontal pistons in 1.0.2

`PistonScript.cs:11-57` chooses a delay on each client. On extension, a horizontal piston checks the Body layer
and knocks down the locally controlled body inside its overlap. The moving rigidbody uses Ground layer 6.
Guest world items collide with that layer for ordinary terrain contacts, so the moving piston excludes Item layer 7
on guests. The host's item position stream carries the resulting shared movement.

Two boxed IP clients reproduced the disagreement on Debug `59dd2da64` and game build `26666273`.
When only the guest's piston extended, its scrap moved from y = 477.62 to y = 476.55 while the host's
scrap stayed at y = 477.62. Both clients kept the same item ID in World custody.

On Debug `482c64890`, `piston-contact-and-custody-fixed-05` placed a native `pistonright` in a clear part of the
surface world. The fixture set the phase and placed each local body in and out of the overlap before invoking
the native update. On each client the body fell on contact and stayed standing outside the overlap.
The same scrap started at x = 13.55 on both clients. A guest-only extension left both readings at x = 13.55,
y = 496. A host extension moved it about 25.05 units horizontally. Both copies settled at x = 38.60,
with a 0.033-unit gap in the sampled positions and the original World custody. Both clients verified 316 patch
targets. The only errors were from offline Steam startup, and the native save and settings hashes matched
their pre-launch readings. The fixture exercised contact and item movement with a staged piston.

## Loot pools

`ItemLootPool` builds a category → item-id table once from the whole item registry (`ItemLootPool.cs:10-27`); the
world's loot rolls draw from a category. That makes a loot table's content a function of the item registry, not of a
per-object list.

### Random liquid contents

On an ordinary layer below depth 10 the game samples terrain for mini
barrels. The placement check tests the ground, so multiple successful
draws can land together. Preserve different item identities even when
their positions nearly coincide. Compare the host snapshot to the guest
by id before diagnosing duplication.

A liquid registration adds a usable substance to the global registry.
The two native random draws, mini barrels and unlabelled cans, use a view
without CUO-injected liquids. Cans retain their additional native danger
list. Recipes, authored contents and saved mixtures use the full registry.

## What the mod must respect

- An opened lockable is destroyed (`health = 0`), so a restored world must not expect it to exist; a save's world-entity
  rows for consumed lockables are satisfied by their absence.
- A container's contents are the item's own state; a replicated item must carry them.
- The host generates stock from the registry and sends its authoritative stock and trade state to guests.
- A guest who bargains, hugs a trader or asks one to move waits for the host's decision.
  Stock, speech and reputation reflect that single decision. A private receipt ties any skill reward,
  mood change, push or bite to the acting body. The actor chooses an eligible limb before the request
  and reports whether it is prosthetic. The host applies the corresponding multiplier to both the
  reputation gain and the credit. Repeating a request retrieves the same receipt.

## Not covered here

- The scavenging tables' numbers and the category list: they come from the item registry's categories; this page maps
  the mechanism.
- The corpse loot path (`CorpseScript`/loot windows) and the shuttle/start-open objects.
