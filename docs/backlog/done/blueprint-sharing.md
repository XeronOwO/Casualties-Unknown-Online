# Share blueprint unlocks and keep skill progression personal

- Status: Done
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
- [x] Cover simultaneous level-up, first craft, replay, loss, wrong run, new world and repeated toggles.
- [x] Exercise host and guest reads, observers, late entry, reconnect and Continue. Check open and closed lists.
- [x] Review all entry points, contracts and current documentation. Record build and test results and limits.

## Verification

The first 323 focused checks passed, including save and Continue with an offline player across a
second cut, owner rebinding, first-craft isolation, stale reports, loss, rule changes and native
patch contracts. The host evaluates a read when received. A personal report remains personal even
if sharing has reopened. A public request received while disabled is recorded privately, including
retries of that operation. A second copy has a new operation ID.

The full build had no warnings or errors. All 8,443 functional tests and 948 normative checks
passed after the new default added three bytes to the rules announcement and the entry measurements
were updated. Full format verification passed.

### Three-client acceptance, 2026-12-28

Passed on the Standard acceptance build `0.1.0+e39bc4e3f6010e278fae6aa70b32750577c236e5`.
Deployment verified 58 files. All three clients installed 376 patch targets. Use a fresh Paradise
run over direct IP, two distinct member identities and the in-process driver. Read costs and
first-craft flags with `recipe-progress` after world entry finishes. Cost zero records the effect of
these controlled reads. A visible row alone cannot identify how the player learned a recipe.

- With the default rule on, use `craft-vessel` and `crafting-row-dynamic-refresh` to make recipe 112.
  The first guest rose from Intelligence 8 to 9 and gained row 1. The host at 7 still had cost 12
  and zero matching rows. Reading blueprint 13 through native item use raised the reader from the
  fixture's 0 to 1 and revealed row 7 locally. The host's open panel gained exactly one row 13
  (18 to 0). Moving the host from 11 to 12 left row 27 hidden at cost 15 on the guest.
- Turn sharing off through the host rule command. The host read 1 and the guest read 27. Each
  retained the original cost for the other's recipe. The late guest received the disabled rule,
  public 13 and neither private recipe. Re-enabling changed none of the three sets.
  Rebuilding the first guest's native table restored 13, 27 and the first craft of 112.
- Use `crafting-browse` on the late guest, close the first guest's list, then use
  `blueprint-open-panel-sync` in repeat mode on the host for a second copy of 1. Both guests
  learned it. The closed panel stayed closed and reopened with one matching row. The browsing
  guest kept filter `i`, selection 24 and scroll offset 1318.17. Disable again and read 2 on the host.
- Save, disconnect the first guest, save again and return to the menu. Continue with the other
  guest. Enable sharing to read 8, disable and reconnect the first guest. All three held 1, 8 and
  13. Only the host held 2. Only the returning player held 27 and had made 112. Decision 162
  gives a player absent from the character cut a new body (Intelligence 7 here). Their blueprint
  and first-craft history survives separately. Skill visibility still follows the current body.
- Descend to depth 1 and Continue with everyone present. The three sets stayed distinct and
  Intelligence stayed at 2, 8 and 8 across this restore. Start another world in the same session.
  All clients returned to costs 12, 5, 12, 18 and 15 for 1, 2, 8, 13 and 27, with 112 unmade.

The host and guests logged 529, 527 and 528 warnings respectively, including 512 native sprite
tiling messages each. Other warnings covered sample content, transport startup, custody, stale
updates, inventory departure and one 30-second start gate on the new world. A concurrent driver
read disconnected. A separate read confirmed the last client's completed entry and reset. Both
boxed guests had two Steam initialization errors each. The host had none. No crafting replication
warning or error occurred. Steam transport, deliberate packet loss and a change of verified host
were outside this live check. Automated checks cover loss and owner rebinding.
