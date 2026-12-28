# Migrate CasualtiesCraft to the CUO mod framework

- Status: In progress
- Priority: Medium
- Category: Mod integration

## Outcome

Players can install CasualtiesCraft as a separate CUO mod, use its features in a shared
world and retain their progress across joins and saves. Keep the project under `src/`
with a clear boundary so it can move to its own repository later. No split is scheduled.

## Run sheet

- [x] Import the licensed artwork and port the declarations, translations and recipe data.
- [ ] Wire the five options, recipe controls, crafting qualities, gating and commands.
- [ ] Adapt tools, wearables, containers, projectiles, structures and interactions.
- [ ] Adapt medical effects, surgery, world events and persistence.
- [ ] Verify the standalone package, restart selection, host and guest behavior and saves.

## Player journey

Players deliberately install the add-on, see it in the Mods tab, and use
the game's inventory, crafting list, equipment slots and medical screen.
A player without the add-on can continue to play a base world. A shared
world using the content requires compatible active copies. Switching off
the mod must leave the current world untouched until shutdown. A missed
dependency or a mismatched join must explain the problem before play.

## Source inventory

The 1.4.0 source has 39 item declarations, three liquids, three placed
objects, two crafting qualities and 138 active recipe declarations. Keep
repair and alternate outputs distinct. The five options cover wearable
order, belt contents and three arrow rules. Preserve per-recipe controls.
There are eight command registrations. The gameplay work includes arrows
and bows, cutting and salvage, batteries and containers, the fuel dispenser,
portable cooking, explosives, equipment, the lime pod and note, blue blood,
mind recovery, the surgical checklist, equipment, operation and aftercare.
Treat commented examples separately from live registrations. The legacy
provider for battery saves is commented out at startup. Check real battery
state through the CUO persistence path.

## Content identity

Use `casualties_craft` as the manifest namespace. CUO declarations own local paths
such as `arrow`. References always name their owner, including native content such
as `casualties_unknown:woodscraps`. The initial import confused game table keys
with public references. Check the actual owner and kind before mapping to a game
key. A missing namespace, shadowed entry or wrong kind must never redirect a recipe.
Do not carry old prefixes or aliases into content, commands, equipment or saves.

Each recipe key names the recipe, independently of its output. For example,
`casualties_craft:recipe.dryfoliage` produces `casualties_unknown:dryfoliage`.
The loader validates the full key before passing its path to CUO. In this catalog
an omitted ingredient minimum means zero. Preserve all nonzero thresholds explicitly.
The public CUO ingredient default follows the native game.

## Reference checks

Pass for registration and game table translation. Compared all 138 recipe rows
with the imported data, including 943 expanded slots. The 518 explicit zero
minimums are now implicit. The 55 previously implicit 0.9 thresholds are explicit.
All 110 native item and 25 liquid paths occur in the corresponding game sources.
The reference tests exercise bare and malformed input, ambiguous slots, same-path
recipes, wrong kinds and owners, shadowed entries and initial vessel contents.

The Release build had no warnings or errors. The 159 focused checks, 8,565
functional tests and 950 repository checks passed. Two audio cases timed out
during a concurrent format check. The full functional suite passed in isolation
without changes to those tests. The solution format check passed. Reproduce with
the root build, test and format commands using Release for build and test.
These checks do not establish live crafting or network behavior.

## Reverse crafting

The game packs metal at 90% condition or better with 10 ml of biochemical
fluid. The add-on unpacks one cube into one metal scrap at 90% condition.
A path guard and the existing eight-level limit already break a direct cycle.
The resolver previously promoted every intermediate output to full condition.
Preserve the declared condition, reject trials without a net gain and bound
all alternatives in a query. Both the panel and the console use this resolver.
The native craft still owns skill-related randomness and item consumption.

Two new resolver tests reproduced an inflated output and a discarded fallback
before the fix. The Release build and 68 focused crafting and catalog tests
passed, including empty cycles, a real starting cube, insufficient fluid,
condition sums, a wide graph, repeated production and a large batch. Formatting
passed for the edited files. The live crafting panel still needs verification.

## Recipe access

A host can change which recipes are allowed while another player has the list
open. Keep learned blueprints, craft history and existing indices on both peers.
Hide disabled entries, release stale selections and pins, reject a queued craft
and omit unavailable intermediate steps from chain suggestions. A separate
character unlock can bypass the intelligence threshold for that player only.
Exclude restricted outputs from random blueprint rolls without retry loops.

The game adapter now reads the optional access policy on registered recipes.
The 218 focused checks passed, including the new reactivation, visibility,
blueprint and stale-click cases. The Release build and 950 repository checks
passed. The music stream watchdog expired at different sample rates during
parallel runs. Running the 15 MusicShareTests separately and the other 8,555
functional checks in a second invocation passed with unchanged deadlines and
assertions. Check the panel, pins and actual rule propagation in game after the
add-on registers its rows.

## Settings journey

Players change wearable order and belt display in their own mod preferences.
Only the host decides how arrows work and which recipes are allowed. Organize
the recipes by category. Show names in the current language, distinguish repairs
and alternative ingredients, and keep a readable account of restrictions for
guests. Closing a category or changing the game language must not reset a rule.
Guests leaving the session recover their own hosting choices. Changing a recipe
rule never bypasses a character unlock or removes a learned blueprint.

## Catalog checkpoint

The standalone project embeds 62 referenced sprites and paired English and Chinese
catalogs. Its own license covers the contribution. No local build output, original
loader, multiplayer dependency or unrelated library is included. The active source
contains 943 ingredient slots, 26 repairs, 19 liquid outputs and 25 previously
crafted flags. Preserve the six per-character surgery gates independently from
the ten outputs excluded from random blueprints. The plushie recipe starts off.

The old configuration also names five inactive recipes. No active definitions exist
for cereal from foliage, salvaged circuit boards, opened stone fruit or either
wood scrap conversion. The two syringe declarations and both main translations
specify 200 ml. An obsolete translation fragment specified 100 ml.

The assembly tests exercise data loading, content IDs, artwork, text, alternate
recipes, ingredient retention and references between mod items and recipes.
Runtime registration, behavior, distribution and game checks are still open.

## Design

Apply `docs/design/mechanics/crafting.md` to the new content. The crafter spends
materials once and both peers see the same result through the ordinary game controls.

## Scope and acceptance

- Inventory the original features, content, configuration, resources, commands and
  dependencies. Map each to a CUO implementation and a check. Identify any unresolved
  feature explicitly. Keep reusable framework changes separate from mod-specific behavior.
- Keep the root copyright unchanged. Give the imported project its own MIT license
  with the approved author credit. Check source, asset and dependency rights before
  publication. Carry notices into distributions. Exclude IDE data, binaries from local
  builds, local paths and unrelated files.
- Use the public mod surfaces for registration, discovery and local configuration.
  Keep shared outcomes authoritative and reconcile late joins, reconnects and restores.
  Verify that the base game and other mods still work without this mod.
- Keep this content out of the base distribution. The proposed layout is one base
  package and independent add-ons for Pinyin Search and CasualtiesCraft. Check that
  installing or updating one never overwrites another or the player's startup choices.
  Pinyin is local. Peers need the same active gameplay content to share a world.
- Build the project, exercise representative recipes and interactions on both peers,
  check persistence, activation and compatibility, and document installation and limits.
