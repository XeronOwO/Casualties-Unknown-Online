# Recursive crafting

- Status: In progress
- Priority: High
- Playtest 2027-01-01 · Case 5

## Design

Resolve shared ingredients in crafting, tracking and execution.

See [`docs/design/mechanics/crafting.md`](../../design/mechanics/crafting.md).

## Run sheet

- [ ] With recursive crafting enabled, test the canteen using two plastic blocks, glowfruit and plant fibre. Check nearby, carried and mixed supplies. Rope and biochemical fluid can each be crafted manually but both the recipe list and pinned tracker report a shortage.

- [ ] Compare the full chain with manual crafting using the same resources. Ensure the plan, tracker and execution agree, consume each input once and handle shared resources, cycles, insufficient supplies and changes while tracked.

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
cycle protection. Two-client inventory and presentation checks are pending.
