# Share blueprint unlocks and keep skill progression personal

- Status: In progress
- Priority: High
- Category: Multiplayer crafting
- Related: [crafting](../../design/mechanics/crafting.md), [crafting search](../done/pinyin-crafting-search-freezes-and-crashes.md), [repair](../done/recipe-unlock-fallback.md)

## Player outcome

A first craft can level up the crafter and reveal new recipes to that player alone. The host can change
**Share blueprint unlocks** during play. It defaults to on. Reading a blueprint while enabled teaches
that recipe to everyone in this run, including disconnected and future members. While disabled, only
the reader learns it. Changing the rule neither retracts knowledge nor publishes earlier private reads.
A second copy read while sharing is on can teach the party a recipe already known privately.

Joining or returning combines all public blueprints in the world with that player's private unlocks.
Preserve these sets across layer changes, saves, Continue and offline saves. A new world starts clean.
Use verified owner keys, including for the host. First-craft rewards, other unlock sources, Intelligence,
experience, and the native reader's selection and feedback stay personal. Update open lists without
disturbing another player's search, selection or scroll position. Leave closed panels closed.

## Design

`docs/design/mechanics/crafting.md` separates personal skill checks from learned recipes.
The host owns the rule and records reads. The native crafting panel remains the only entry point.

## Correction and evidence

The previous design conflated a list refresh after a local level-up with permission to publish skill
progression. Its tests repeated that assumption. On build `8da5305d6` a guest crossing Intelligence 8 to 9
made recipe 1 visible on a host at 7 despite its requirement of 12. The reverse check exposed recipe 27
to a guest at 10. Both are defects. On that build, a real blueprint for recipe 13 lowered its requirement
from 18 to 0 on both peers and survived a table rebuild. Preserve that behavior when shared.

The installed build's `Item.cs:4773-4790` applies one blueprint and awards reader experience.
`Recipe.cs:102,183-190` evaluates visibility and first-craft rewards independently. An experience gain
during a read can reveal more recipes. Only the actual blueprint qualifies for distribution.

## Run sheet

- [x] Separate the previously conflated outcomes and record the counterexamples.
- [x] Replace skill discovery and inferred zero-cost snapshots with explicit blueprint facts.
- [x] Wire the host rule, default and help in both languages. Preserve scope across retries and toggles.
- [x] Save and restore the world set and verified personal progress. Reapply after native table replacement.
- [ ] Cover simultaneous level-up, first craft, replay, loss, wrong run, new world and repeated toggles.
- [ ] Exercise host and guest reads, observers, late entry, reconnect and Continue. Check open and closed lists.
- [ ] Review all entry points, contracts and current documentation. Record build and test results and limits.

## Verification

The first 323 focused checks passed, including save and Continue with an offline player across a
second cut, owner rebinding, first-craft isolation, stale reports, loss, rule changes and native
patch contracts. The host evaluates a read when received. A personal report remains personal even
if sharing has reopened. A public request received while disabled is recorded privately, including
retries of that operation. A second copy has a new operation ID.

The full build had no warnings or errors. All 8,443 functional tests and 948 normative checks
passed after the new default added three bytes to the rules announcement and the entry measurements
were updated. Full format verification passed. Live checks are pending.
