# Food and hand feeding

## What the player does

The player can use food on themselves or drag an item onto a teammate's use circle. A teammate
eats from the giver's hand. The giver keeps the item, including any container or peeled fruit
left by the action. The eater needs no free inventory slot.

## What the game itself does

Retail `27388784`, `Body.cs:2756–2762`, calls `item.Stats.useAction(this, item)` for a usable item.
`Item.cs:5983–5999` uses `body.Eat(8.5f, 1f, 1)` and subtracts one condition for cooked flesh.
`Item.cs:3002–3017` checks `body.stamina > 30f && !body.disfigured` before opening a stone fruit.
The last portion of a bucket leaves a container (`Item.cs:3194–3208`).

## Rules and states

`GameSolidFoodFacts` reads the registered `useAction` with `UseActionInstructions`. It recognizes
feeding, explicit destruction and in-place replacements, including an action that only opens an
item. The cue and the release ask `SolidFoodAdmission` about the same definition. Unreadable
actions stay unavailable. The game supplies the amounts, condition cost, sound, body reactions,
random rolls and requirements. A closed stone fruit requires stamina above 30 and an intact face.
Its action spends stamina and energy, applies pain, drops slot 2 and creates an open fruit.

The can rolls its ingredients once before its first report. Each liquid ID keeps
its matching dose, including repeated IDs. `NonDescriptCan.cs:35–62,76–79` draws
only when no IDs exist and consumes `liquidWeights[i]` for each entry on every bite.
The paired lists travel with the item through transfers and saves. Invalid edits
cannot replace only one half of the pair.

## Refusals

| Condition | Message key |
|---|---|
| The offered item is no longer carried or is worn | `refusal.not_carrying_the_item` |
| The item cannot be used this way | `refusal.cannot_be_used_this_way` |
| The recipient is dead | `refusal.patient_is_dead` |
| The recipient is unconscious and not asleep | `refusal.patient_is_unconscious` |

## Who judges

1. The host resolves the offered ID through its container chain. The outermost carried item
   determines the current owner. A worn pack may hold the offered item. The worn pack itself
   cannot be offered. Pickup and take-out record the native landing slot directly. Character
   reports can arrive later, so only an unregistered initial grant needs a snapshot lookup.
2. A living, conscious or sleeping recipient can eat. `ItemActionGrants` records the eater,
   giver, instance and definition. The host sends `TargetEatsTheItem` once for the admitted use.
3. `NativeSolidFoodEat` resolves the eater's local copy or the giver's standing object. It runs
   `Body.UseItem` in the native item sound scope. An empty hand temporarily holds the standing
   object so native slot reads work. With full hands the object is positioned at the eater.
   The arrangement is undone in `finally`. The gesture transfers no inventory ownership.
4. `ItemReplacementObservation` records the delegate's creation or pickup and excludes the original
   object. The allocator checks the observation before allocating or reading an ID. A replacement
   is removed from the eater's scene immediately. It receives no independent spawn or pickup.
5. After the action returns, `ItemUseSync.ReportMeal` sends one result with remaining condition,
   native exhaustion and any replacement. The general use hook ignores the temporary object.
   A replacement supplies its own condition. An exhausted `destroyAtZeroCondition` item without
   a replacement is consumed, as is an item whose action explicitly destroys it.
6. The host spends the admission once and checks the giver and definition again. It commits the
   final definition and condition on the same instance at the same location. Both the character
   snapshot and reconnect inventory use the resulting root, including surviving siblings.
   A duplicate outcome or one arriving after handover cannot update the new holder's item.

## What travels

The host names the eater, giver and item instance. The eater reports condition, consumption and
any replacement definition and condition together. The item ledger and result reach both peers.
Body changes travel with the affected player's own reports.

## What the player sees and hears

The eater hears the native sound and sees the body's response. The giver sees the remaining
portion, the single replacement in the original slot or the cleared slot after consumption.

## Records

`retail-food` compares native effects and both item ledgers for a mixed drink, cooked flesh and
stone fruit. `ItemUseTests.TheReplacementOutcome_RenamesOneRegisteredItemOnBothPeers` checks the
replacement and a repeated report. See [native steps](../../backlog/done/cross-player-eat-skips-native-steps.md),
[item classification](../../backlog/done/mod-cross-player-solid-food-semantics.md) and
[random effects](../../backlog/done/cross-player-item-use-random-determinism.md).

## Gaps

The host can recognize a replacement action. A mod may choose the resulting definition at run
time, so that result is observed on the eater's client.
