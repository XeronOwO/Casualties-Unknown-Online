# Recursive crafting

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 5

## Design

Resolve shared ingredients in crafting, tracking and execution.

See [`docs/design/mechanics/crafting.md`](../../design/mechanics/crafting.md).

## Run sheet

- [x] With recursive crafting enabled, test the canteen using two plastic blocks, glowfruit and plant fibre. Check nearby, carried and mixed supplies. The original list and pin reported a shortage even though manual crafting worked.

- [x] Compare the full chain with manual crafting using the same resources. Ensure the plan, tracker and execution agree, consume each input once and handle shared resources, cycles, insufficient supplies and changes while tracked.

## Player outcome

A player who could make the intermediates by hand can select the final
recipe directly. With the feature enabled, the crafting list and pinned
recipe should agree for the same ingredients in reach. Picking an item up,
dropping it nearby or leaving it behind updates both views. A teammate
using an ingredient first must never lead to a duplicate item or a charge
for a step that cannot be performed. Respect ordinary restrictions on
ingredients, recipe knowledge and tools. Preserve direct crafting when
the feature is disabled. Check the original case and other recipes that
use the same materials in different steps.

Keep the native marker for materials already available. Show a yellow
wrench beside missing materials that can be made from supplies in reach.
Leave genuine shortages marked as missing. The detail view and pinned
tracker must agree even when only some missing materials can be made.
The marker should fit the existing row and require no extra action.

## Investigation and implementation

The previous panel supplied a label and tooltip only. Its inventory reader
omitted ground items and its recipe reader discarded liquid outputs, including
both sources of biochemical fluid. The native craft button tried the final
recipe alone. The list also refreshed its tint independently of the plan.

The resolver now shares stock across solid and liquid steps. The panel and
pin show which ingredients can be made. A single craft press rechecks each
step against the live native recipe and waits for spent items to retire.
The normal skill roll, experience and multiplayer report apply to each step.
If a step fails or supplies disappear, keep the items made so far and stop.

The initial focused run reproduced five failures. All 149 focused checks
now pass, including partial checklists, spent stock, vessel capacity and
cycle protection. Formatting passed. The corrected documentation checks and the
log reader test that timed out in the first run passed in the focused rerun.

## Two-client verification

Tested the signed Release build `c31581e81` in two isolated Direct IP
clients with all 61 deployed files verified. The host used English and the
native high-contrast frames. The guest used Chinese and standard frames.
Both used Intelligence 7. Repeat with the optional recursive mod enabled,
the canteen selected and pinned, and no spare ingredients nearby.

- Start with two plastic chunks and two foliage items. Both views marked
  rope with a yellow wrench and fluid with a red cross. Adding one glowing
  fruit changed only the missing fluid marker. Counts remained 2/2, 0/1
  and 0/1. Both wrenches were visible in the existing icon slots and did
  not receive pointer input. The tooltip listed rope before fluid.
- On the guest, drop the foliage and fruit. When the host picked up the
  only fruit, the open list dimmed and the pin reverted to a missing fluid.
  Pressing the result consumed nothing. Return the fruit and press the
  result once. Both clients showed one canteen and no loose ingredients.
- Repeat with the host carrying all five items, then with the guest using
  all five from the floor. Each click made one canteen. The host received
  three reports per guest chain with 2, 1 and 4 inputs and one product each.
- Make rope and fluid manually on the host. The pin and tooltip dropped
  each completed step in turn. With both available, the native result
  button produced the same single canteen and used the same inputs.
- Mark the only fruit as a favourite between the first two steps. Only
  rope was made. Both peers retained it, both plastics and the fruit.
  Remove the favourite and press again. Only the two remaining steps ran.
  Both clients ended with five canteens across the five trials, including
  one placed on the floor. Transient item custody differences converged
  to zero on both clients. Neither log contained a crafting exception.

This checks a competing pickup before the click and a change between
steps. It does not simulate simultaneous requests under packet loss.
