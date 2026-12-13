# Give and take: moving an item between players

Handing an item to a teammate, and taking one from their displayed backpack.

## What the player does

Opens a teammate's backpack by dragging an item onto them (or through the member menu), then either releases an item of
their own over a slot or a container inside that pack (a GIVE), or drags an item out of the pack into their own inventory
(a TAKE). The player expects the item to change hands exactly once: it leaves the giver's inventory and appears in the
receiver's, in the place the player aimed at, with the container it was aimed inside if it was aimed inside one.

**The drag may start on an item lying in the world.** The game's own press branch takes the item under the pointer from the
`Item` layer FIRST and makes it the dragged item — `PlayerCamera.TryPickupFromWorld` (`PlayerCamera.cs:1423`, `:1423-1441`:
`Physics2D.OverlapPoint(…, LayerMask.GetMask(new string[] { "Item" }))` → `if (collider2D.TryGetComponent<Item>(ref item)) { this.dragItem = item; return; }`),
with the body/limb layers and the descriptor/ground layers as the fallbacks and `this.dragItem = invButton.GetItem()`
(`:1413`) / `this.dragItem = itemLabel.refItem` (`:1407`) as the OTHER two entrances.

A world item is therefore a legal drag start, and its HAND-OVER has an explicit DESTINATION — the slot or container the player aimed at on the
teammate. That is the whole design input (user ruling 2026-10-25): the transfer is one move from the world to that destination, NOT a pickup into
some slot of the giver's body followed by a second move. The intermediate step a first implementation tried (pick it up into the first free slot,
then give) was rejected on the machine twice: it swallowed the item, and once the give was refused the item stayed in the giver's body **at the
arbitrary slot the pickup had chosen** — the user's "the items ended up in the host's backpack, in completely wrong positions". A destination the
player did not choose is never a place to put their item, not even for one frame.

The host decides custody in `Runtime/Session/PlayerInteraction/PlayerRemoteInventoryIntentService.cs`.
If the giver does not carry the item, only `GiveToBody` with `_take.IsWorldItem(msg.ItemInstanceId)` can reach
`ForwardWorldPickupToDestination(msg)`. The receiver runs the native pickup. An unknown item stays put.
See the [ground hand-over record](../../backlog/done/give-from-the-ground-swallows-the-item.md).

## What the game itself does

**The gesture chain, end to end, read before any behaviour is judged.** One gesture carries every destination, so the whole chain is written here once
instead of being inferred from a diagnostic's field name (the 2026-10-28 lesson: `DisplayedBackpack` was read as "put it in the backpack" while the branch
that consumes it says the ring's CENTRE is the use/wear target).

| # | The game does (native, quoted) | What CUO adds or changes |
|---|---|---|
| 1 | `PlayerCamera.Update` → `HandleInput` (`PlayerCamera.cs:1327`), which returns at once while the GAME's console is open (`:845-848`) | nothing |
| 2 | `Input.GetKeyDown(KeyBinds.GetBind("toggleinventory"))` flips `radialOpen` (`:933`) — the ring is a TOGGLE, one DOWN per flip | the acceptance channel stages that key; a batch must READ the state, not count presses |
| 3 | `HandleDragging` (`:1355-1363`): DOWN `iteminteract` → `HandleStartDragging`, UP → `HandleReleaseDragging` | CUO's modal suppresses the whole of `HandleInput` by design (`PlayerCameraHandleInputPatch`), so no key reaches the game while its window is open |
| 4 | `HandleStartDragging` (`:1367-1393`): conscious, `allowUseItem`, then `TryPickupFromUI`, else `TryPickupFromWorld` | nothing |
| 5 | `TryPickupFromUI` (`:1396-1418`): an `ItemLabel`, or an `InvButton` whose `Overlaps` is true — a pure distance test into the ring's annulus, `152 < d/uiScale ≤ 281` (`InvButton.cs:31`) | nothing; a batch must stage `Input.mousePosition` or `Overlaps` sees the real pointer |
| 6 | `HandleReleaseDragging` (`:1456-1497`): pickup check → `TryPerformUIActions` (inventory → radial → special, `:1500-1518`) → else the world action | CUO decides which of ITS destinations the release means (`PlayerCameraDragUsePatch` → `GiveGestureModePolicy`: own UI, then a displayed backpack, then the world) |
| 7 | The displayed backpack's CENTRE is the use/wear of the player it displays (user ruling 2026-10-23, cited at `:83` of this page) | `PlayerCameraDragUsePatch` runs the use on the DISPLAYED player instead of the giver |
| 8 | A slot under the pointer requests a give | The receiver resolves placement for a carried item; a ground pickup must fit the requested slot |

**One release, one destination.** Body overlap can open a teammate's pack. A hit on the displayed slot or container takes
priority over centre use. Only a release outside both keeps the game's world action. The [drag cue](../surfaces/drag-cue.md)
and release use the same checks. A rejected hit never falls through to self-use or a drop.

Both directions are the game's own custody operations: an item moves into another holder through the game's container and
pickup path (`Container.LoadItem` for a container, the body's own pickup for a slot), and leaves one through the
container's unload path. The transfer's sound, the container's refresh and the item's own presentation are produced by
that path, not by the gesture.

`PlayerCamera.cs:1642` plays the release click. A container load can also play `PlayBackpackSound()`
(`PlayerCamera.cs:1746-1748,1826-1828`); the giver does not add a cloth sound for a slot-to-slot move.

## Rules and states

- **A proxied drag's intents ARE the native body's own calls, so the body must run.** The release window does not classify a gesture on its own:
  `RemoteDragIntentCapture` records what the native body did (`CaptureDropItem`, `CapturePickUp`, `CaptureUseItem`, `CaptureWearItem`, …). Clearing the
  drag before the body ran — an attempt to stop a proxy being mutated — removed those calls, and every proxied release answered "produced no intent"
  (measured 2026-10-26, then reverted). Only the owner drops the real item. See the
  [remote backpack drop record](../../backlog/done/drop-out-of-a-remote-backpack-keeps-the-item.md).
- **A local drag never mutates a display proxy.** In `GameAdapter/DragGiveTargetResolver.cs`, an ordinary item in
  a remote container must still belong to the displayed bag (`parent != camera.currentContainer` rejects the hit). Its `InvButton` is not a body
  slot (`InvButton.cs:26,181-187`). A container is itself a destination, so a nested bag cannot redirect the item
  into the parent if the native stacking rule forbids the move. A body slot can be empty. A stale proxy or
  missing container identity consumes the gesture without sending it.
- **An open bag follows its instance.** The native panel holds `currentContainer` and child `refItem` references
  (`PlayerCamera.cs:3081,3131-3142`). `CloneInventoryRenderer.CanReuseProxy` never retags a bound object as a
  different instance. When two identical bags trade places, `RemoteBackpackView` finds the opened ID on the
  same owner after the old proxies disappear. If it is gone, only the container panel closes. During that
  refresh, a release on the old panel neither gives nor drops an item, even when dragging a teammate's proxy.
- **The gesture's context is one pure decision, re-read every frame.** `src/CasualtiesUnknownOnline.GameAdapter/GiveGestureModePolicy.cs`
  decides three modes — own UI wins over a displayed backpack, and a displayed backpack wins over the world — reading them
  from the game's own state every frame rather than from the last input that changed it, "because the native while-dragging
  body forces the ring open when the cursor crosses a body collider, so a mode inferred from 'the player pressed Tab' would
  be wrong the moment the native path changes it".
- **The destination is a LADDER, and its rung travels with the transfer.** The user's 2026-10-17 ruling gives the order the
  code implements: `src/CasualtiesUnknownOnline.GameState/Domains/Players/PlayerInventoryDestination.cs` declares `BodySlot`
  (the default, "every transfer that names no container"), `Container` (a container the recipient carries or wears) and `Drop`
  ("a world drop at the recipient's own position — the last rung, when no slot and no container"), and the chosen rung
  "travels with the transfer fact so the receiving client applies the rung the host chose instead of re-deciding it".
- **A transfer between two bags never becomes a world item.** `TransferItemCommand` is its own command because "a carried
  item changes owner without leaving the carried location (a cross-player transfer from one bag to another). This is not a
  pickup/drop: the item never enters World" — so a transfer is one custody change, not a drop followed by a pickup.
- The two destinations are mutually exclusive: a release over an ITEM means "into that container", a release over a slot
  ring means "onto that body slot".
- **The displayed backpack's ring shows its USE CIRCLE, and the release on that circle is R10.** The remote view draws the focused clone's own
  native ring — body slots around it and the inner use circle — because the highlight a player reads is `radialCircle.color`, which only the
  game's own while-dragging body sets (`PlayerCamera.cs:1791-1800`, when the pointer is on the `RadialCenter` tag AND the ring is open AND the
  pointer is inside the circle). Hiding the component therefore hid the affordance and removed the tag from every UI raycast at once, and the
  release fell through to the world drop: the user's 2026-10-25 report ("dragging the flashlight to the central use area showed no circular
  highlight, and the item fell out") is that pair. The rule: the ring including its circle is the game's, the centre release is R10's
  (`PlayerCamera.cs:1640`), and the intent it becomes is the owner's replay.
- A pack that is view-only accepts neither direction, and the gesture is refused before anything is sent.
- An item without an authoritative identity cannot be named, and the gesture is refused instead of transferring "the
  first match".
- A destination that no longer holds when the host applies the transfer is refused by name; the item stays where it was.
- **A refused inventory intent comes back as an answer, not as silence.** `InventoryIntentRefusedHandler` states the defect
  it closed: "before this arrived, a refused gesture was indistinguishable from a gesture that silently did nothing … the
  client had already written its positive capture line, and every refusal lived in the host's log" — and the rule it serves
  is the family's own: "a report the receiving side contradicts is answered, [so both sides end] up agreeing".
- **The answer names where the item WENT, not where it was aimed.** The host's ledger keeps the destination it was told and
  must be corrected by the placement outcome: the recorded defect is "The host's ledger keeps the destination it was told,
  not where the item went", with rows read on the machine and its 60 ms window judged by the user's ruling because it
  cannot be produced by hand.
- A container that cannot hold the item (weight, kind) refuses it by name.
- **A trade is priced from the item's own value, and the trader's multiplier is a curve over reputation.**
  `ItemInfo.GetValue` (`ItemInfo.cs:28-50`) is "`value * condition`", scaled by remaining rounds for ammo and by the item's
  liquids ("`amount * 0.001f * valuePerLiter`", capped at `50f`); `DefaultValue()` caps a default liquid stack at `1.5f`; and
  `TraderScript.ValueMultiplier()` is `valueMultiplierCurve.Evaluate(reputation * 0.01f)` — so a trade is arithmetic on the
  item's own state and the trader's standing, never a CUO price table.

## Refusals

| Condition | The player reads |
|---|---|
| the pack is view-only | the backpack notice's own "gesture refused" line |
| identity missing or wrong owner on the hit | `remote_backpack.not_synced` |
| occupied or incompatible slot for a ground pickup | `remote_backpack.occupied` or `remote_backpack.hand_only` |
| incompatible container | `remote_backpack.cannot_store` |
| wound-only action or unsupported centre use | `remote_backpack.medical` or `remote_backpack.cannot_use` |
| source out of reach or blocked | native `alertitemfar` or `alertitemblocked` (`Body.cs:1449-1460`) |
| the destination is gone or full | the answer names the destination that no longer holds |
| the host rule forbids remote inventory manipulation | the host's rule name |

Each of these reaches the player as a sentence in their own language; the wire carries the key, never prose.

**A body slot on the wire is `slot + 1`; 0 means "no slot".** protobuf-net omits a 0-valued int, so a plain `int Slot` field cannot name slot 0 at
all — and slot 0 is a legal destination. The placement answer and the placement outcome both carry the encoded value; the host decodes `- 1` before it
compares or commits. The defect this removes: a give whose receiver answered "slot 0" arrived as the field's default, the host read it as "accepted
without naming a slot or a container", and the hand-over was refused by name while nothing moved (measured 2026-10-26 with the in-process release; the
same trap `CharacterDataMsg.HandSlot` documents).

**Only the native world branch can supply a missing drop.** In `reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:1626-1630,1812-1873`,
`TryPerformUIActions` consumes releases onto the trader, a container background, a wound or a local UI control before `TryPerformWorldActions`.
The absence of a slot or centre hit does not imply a world release. For a slotted proxy the native `HoldingItem` check can still fail, as in
the [empty-space drop record](../../backlog/done/drop-out-of-a-remote-backpack-keeps-the-item.md). The required Items hook
`PlayerCameraDragUsePatch.ProxyWorldReleasePatch` waits for the native world action to finish. `RemoteDragIntentCapture.CompleteWorldActions`
supplies a single `DropItem` only for the same slotted proxy with the wound view closed, a drag **over** 10 screen pixels and no captured
action, refusal or deliberate no-op. A captured container move or wearable drop never gets an extra held-item drop.

**Occupied slots.** A carried hand-over asks `GameAdapter/Items/RemotePlacementResolver.cs` for
`LocalBodyPlacement.FirstAcceptingSlot(body, probe, requestedSlot)`. If the requested slot is occupied or incompatible,
the receiver checks other free slots in index order. No acceptable slot means refusal. The answer fixes the exact
placement. A ground pickup instead uses `body.PickUpItem(item, targetSlot, false)` in `GameAdapter/RemoteIntentApplier.cs`.
Neither path drops the occupant. A named container never falls back to a body slot.

**A release names ONE destination, and the applier reads that one value.** A hand-over's destination is either a body slot or a container — never
both, never neither — and the receiver's placement branch consumes the SAME value the sender's release named. The rule exists because the two operands
travelled separately and one branch read only the slot: a ground item dropped into a teammate's trashbag landed in their body instead, because the
world-item branch of `RemoteIntentApplier.ApplyPickUpToSlot` never looked at the container operand (user report, 2026-10-26). Every placement branch
now takes both operands and answers the container first (`ApplyMoveIntoContainer`, the game's own `CanHoldItem` guard), so a destination cannot be
silently replaced by another.
## Who judges

The host applies the custody change, because custody is a host fact. The receiving client then materialises the item in
its own inventory and shows it; the giving client removes it from its own. A member's request travels to the host and the
host's answer travels back, so a refusal is visible on the side that asked.

## What travels

Each transfer names the players, the item instance and its destination. The recipient gets the item's label and colour
swatch, including those of every child. A return or a world drop uses the same fields. The recipient does not recalculate
the colour from their own favourite settings. A viewer's [private star](../model/item-custody.md#a-players-own-marks-on-an-item)
is separate. The native writes are in `reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:841-865,1908-1915`.

The [transfer projection](../../../src/CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction/PlayerInteractionKernelCodec.cs)
uses `ItemKernelCodec.ToCharacterItem` at every depth. The [item state](../../../src/CasualtiesUnknownOnline.GameState/Domains/Items/ItemData.cs)
comparison treats a label or swatch edit alone as a change, even if the item stays in the same container. On reconnect,
the [restore merge](../../../src/CasualtiesUnknownOnline.Runtime/Session/CharacterData/TransferTableRestoreMerge.cs) keeps the
owner's customization on an existing snapshot item and takes the transferred state when adding a missing one.

## What the player sees and hears

The item leaves the giver's hands and appears in the receiver's pack or slot. The transfer is the game's own, so its
sound and the container's refresh accompany it.

## Records

`../../architecture/surfaces.md` (inventory give/take row), `../model/item-custody.md`, decisions 155 and 156. Accepted:
`../../backlog/done/local-item-into-remote-display.md`, `done/remote-backpack-access-policy.md`.

## Gaps

- Check the click and slot animation against a rejected destination and a live container refresh on two clients.
- A take that lands in the taker's own backpack container (rather than a body slot) has no dedicated page yet.
