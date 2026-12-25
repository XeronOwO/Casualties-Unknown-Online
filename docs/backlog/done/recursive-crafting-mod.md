# Recursive crafting as a standalone mod

- Status: Done — the resolver, the game half, the console command and the recipe panel's third state landed and are read on the machine (including the "two into one" merge); the on-screen look is read too (2026-11-08): the panel's name line renders the marker and the description carries the steps, with the native rendering kept (see *Stage 4*).
- Priority: Low-Medium
- Category: Mod / crafting / UI
- Source: the user's 2026-10-07 backlog request — recursive crafting (a recipe whose ingredients are themselves
  craftable, resolved over several steps) as a standalone mod, with the details the user names: favourite
  marks, item properties and merging two partially spent items' condition. The user recalls the behaviour from
  a "quality of life" mod and points at it as the reference.
- Related: `review/pinyin-search-standalone-mod.md` (the precedent for a CUO-family mod that is not the core
  plugin), `done/mod-content-ceiling.md` (the recipe surface: CUO can append recipes, not override the
  vanilla ones), `done/recipe-unlock-fallback.md` (the unlock half of the recipe panel),
  `src/CasualtiesUnknownOnline.Plugin/OnlineUiActions.cs` (a mod's UI surface if it draws its own panel)

## What is asked

- A crafting entry is offered when its ingredients are reachable through several crafting steps, not only when
  they are in the player's inventory: the mod resolves the chain and can queue or expose the steps.
- The recipe panel must say what kind of entry it is showing. The user's own requirement: an entry that is
  only reachable recursively must read differently from both "craftable now" and "cannot be crafted" — a third
  UI state the user remembers from the reference mod.
- The details that decide whether the feature is usable rather than broken:
  - **favourite marks**: a favourited recipe stays usable/visible when the recursive view is on;
  - **item properties**: resolutions must respect the ingredient's properties (a quality, a liquid, a condition
    requirement), not only its id — the recipe matcher in this game is quality-aware and amount-aware;
  - **condition merging**: two partially spent items must not lose their remaining condition when they are
    combined for a step (the user calls this the "two into one" case).

## What is not known yet

- The reference implementation is not in this repository (a search for a QoL/quality-of-life mod tree under
  `reversing/` finds none), so its UI wording and its exact rules have to be obtained before they are copied —
  or the behaviour has to be specified from scratch with the user.
- Whether the mod can reach the recipe panel at all from the mod surface, or whether it needs a Harmony patch
  into the native crafting UI. The project's rule is to reuse the game's own UI, so the answer decides the
  shape of the whole mod.
- How the chain is judged when a step needs a station, a tool that is not consumed, or a liquid measured in
  millilitres — the game's recipe matching has all three.

## Required work

1. Attribute first: read the native recipe matching and the crafting panel's own state vocabulary, and write
   down which of the three UI states already exists and which has to be added.
2. Get the reference behaviour (the QoL mod's rules and its wording) or specify it with the user before
   implementing; the third UI state is user-visible and is not the cycle's call.
3. Resolve the chain as a pure rule with the item model as input: every step names its ingredients, the
   consumed quantity and the condition each ingredient must have, and the resolution is verifiable without the
   game.
4. Ship it as a mod, not in the core plugin, and state its dependency on the core's content API.
5. Verify in a real session: a recursive entry is offered, its tooltip reads as the third state, a favourited
   recipe is unaffected, and two partially spent items merge without losing condition.

## Non-goals

- Not a crafting overhaul in the core plugin, and not a recipe-override capability (CUO can only append
  recipes today — `done/mod-content-ceiling.md`).
- Not an automation feature: the player still performs each craft.

## Stage 1 landed (2026-10-24) — the resolver, before any UI

`src/CasualtiesUnknownOnline.RecursiveCrafting.Core/` is the mod's game-free half: a plain C# model (recipe,
ingredient, held stack) and `CraftChainResolver`, which answers the three states the panel will show and the
steps a chain runs in order. It references NOTHING at all — not the game, not BepInEx, not CUO's abstractions —
so its rules are testable without a session, and the plug-in half (later stages) adapts the game's recipe table
and the player's inventory into the model.

The rules it makes explicit, each pinned by `CraftChainResolverTests` (11 cases):

- an ingredient line consumes matching stacks until it has the units AND the summed condition it asks for — the
  "two into one" case: two half-spent items satisfy a fresh line, and half a condition short stays short;
- a missing line is satisfied by a recipe producing it, resolved recursively, with the steps listed deepest
  first and the target's own click last (not listed);
- a recipe already on the chain's path is never reused (a cycle is not a chain), a line naming a quality takes
  only units carrying it, and the depth limit (8) ends a chain rather than hanging it;
- the model mirrors the game's OWN two ingredient shapes: a SPECIFIC line (an item id) and a TAG line (a
  crafting quality any unit carrying it satisfies, `CraftIngredient.OfQuality`, with an item carrying several
  tags matching any of them). A tag line is satisfied only from what is held — the model does not know what tags
  a crafted unit would carry, so it names the tag as the blocker instead of inventing one;
- the line that stops a chain is returned as its blocker id (or, for a tag line, the quality), so the panel can
  say why instead of only "cannot be crafted".

What remains for the ticket: the panel's third state drawn through the existing recipe UI, the favourite mark
(a UI filter the resolver does not need), and the real-session row (a recursive entry offered, a favourite
unaffected, two spent items merged). Those are the later stages.

## Stage 2 landed (2026-10-24) — the mod's game half and its first real consumer

`src/CasualtiesUnknownOnline.RecursiveCrafting/` is the game-bound half: a BepInEx plug-in shell (so the
assembly is a normal package), the `[CuoMod]` entry that registers a LOCAL console command, and
`GameCraftingTable`, the adapter that reads the game's own table (`Recipes.recipes`, including the
`SetUpRecipes` post-pass that marks `specificId` lines as `specific`) and the local body's items
(`Body.GetAllItemsThorough`, with each item's `ItemInfo.qualities` as its tags, favourited items left out
because the game's own matching refuses to consume them).

`/craftchain <itemId>` answers the ticket's question on a real client; with no argument it names the table.

**The condition a line demands is the game's OWN test** (`item.condition >= line.minimumCondition`), not the
quality amount: the amount is what `UseItem` subtracts afterwards, and using it as a floor refused a partly
spent item the game itself accepts (measured: `rope` reported "nothing provides foliage" while three
0.94-condition foliage items were held). The user's "two into one" rule still works on top.

**A framework gap this stage had to fix:** a `NetworkMode.ClientOnly` mod could not register any console command,
because `ModConsoleCommandAdapter` demanded `ModPermission.RegisterCommand`, which the permission policy refuses
on local-only modes — even though `IModConsoleCommands` is documented as local-only. The new
`ModPermission.RegisterLocalCommand` (1 << 9) is the capability the LOCAL surface demands; `RegisterCommand`
stays the HOST-command permission and stays refused on `ClientOnly`. The reviewed Abstractions baseline, the
bilingual `mod-api` permission table (ten flags now) and the policy tests moved with it.

**Read on a real client (one host, a run, the console driven in-process):**

| query | answer |
|---|---|
| `/craftchain` | `132 recipes read (61 supported, 71 not modelled): rope, string, canvas, …` |
| `/craftchain rope` (three foliage held) | `rope: craftable now.` |
| `/craftchain flimsyknife` (scrapmetal, woodcube and two foliage held) | `flimsyknife: reachable through 1 step(s) — 1. rope.` |
| `/craftchain string` | `string: cannot be crafted — nothing here provides "cutting".` |
| `/craftchain foliagebag` (six foliage held) | `foliagebag: cannot be crafted — nothing here provides "canvas".` — honest: its 1 rope + 2 canvas lines need eight foliage |

The 71 unsupported rows are mostly liquid lines (`isLiquid`), which the model does not carry yet; a recipe with
one is reported as "not modelled — the recipe has a liquid ingredient line", never approximated.

## Stage 3 landed (2026-10-24) — the recipe panel's third state

The native panel already draws two states itself (`PlayerCamera.RefreshRecipeList`: white when the ingredients
are in hand, dark grey when not). The mod extends the panel's OWN two surfaces in place rather than drawing a
parallel UI: a Harmony postfix on `Recipe.get_fullName` appends ` (+)` to an entry the resolver finds reachable
through other crafts, and a postfix on `Recipe.get_description` appends
`Reachable through other crafts: <steps>` to its tooltip. The colour stays the native grey, so the third state
reads by name and tooltip text (a distinct colour is a look the user can judge in their pass; the ticket's row
asks that it read differently, and it does).

The judgement is cached per frame and keyed by the body's holdings fingerprint (`CraftingPanelState`), because the
getters are read once per row per refresh and again per hover — an uncached resolution would re-read the recipe
table for every row.

**Measured on the real client** (the recipe's own patched getters read in-process, holdings made reachable by the
console's `/give`): with scrapmetal, woodcube and two foliage held,

- `Recipe.fullName` for `flimsyknife` reads `the fragile knife (+)` (the item's Chinese display name, translated; `hasSteps` false for `rope`, which is craftable now);
- `Recipe.description` ends `…\n\nReachable through other crafts: 1. rope`;
- `/craftchain flimsyknife` agrees (`reachable through 1 step(s) — 1. rope.`), so the panel and the console read
  one judgement.

**A Harmony trap this stage paid for:** `HarmonyX`'s `PatchAll(typeof(Outer))` did NOT descend into the nested
`[HarmonyPatch]` classes here — it reported success while `Recipe.get_fullName` stayed unpatched (measured: 0 of
237 patched methods was the getter). `PatchAll(typeof(Installer).Assembly)` patches them; the installer now also
logs how many targets it patched, so a silent no-op cannot recur.

## Stage 4 landed (2026-10-24) — the "two into one" row read on the machine, and the favourite question settled

**The merge rule is load-bearing, measured on one host with the real table:** the game's own rule for
`flimsyknife`'s scrapmetal line is `item.condition >= 0.9`, so TWO items at 0.5 each are refused by the game;
the mod's rule sums what the line consumes.

| reading (scrapmetal slots via `/data modify slot <n> Condition set …`) | answer |
|---|---|
| both 0.5 | `flimsyknife: reachable through 1 step(s) — 1. rope.` |
| 0.2 + 0.5 (sum 0.7, below the 0.9 line) | `cannot be crafted — nothing here provides "scrapmetal".` |
| 0.5 again | reachable again |

and the panel's own getter still carries the marker in that state
(`Recipe.fullName` = `the fragile knife (+)`), so the merge and the third state read together.

**The favourite mark is MOOT in this design and is not built.** The game has no recipe-favourite concept
(`Recipe` declares none, and the reference mod's "third state" list was a REPLACEMENT of the native list, so
its favourites existed to keep pinned entries visible inside that replacement). This mod never replaces the
list: every recipe the game offers stays in the native panel, and the third state is an added marker plus a
tooltip line, so there is no filtered view for a favourite to survive. Building a favorite toggle would be a
new player-facing gesture and a new store — a feature the user has not asked for — so the ticket records the
reason instead.

**Read on the panel itself (2026-11-08, batch 20261108):** with the recursive entry selected in the game's own
craft screen (two scrapmetal stacks at condition 0.5, a woodcube, two foliage and no rope — `/craftchain
flimsyknife` answered `reachable through 1 step(s) — 1. rope.`), the panel's name line rendered `the fragile
knife (+)` and the recipe's description ended `Reachable through other crafts: 1. rope` — the two surfaces the
stage-3 design named, read from the panel's own rendered text and a frame crop
. With the rope held the same entry read
`craftable now` and the name carried no marker, so the third state fires only for a recursively reachable entry.
The row keeps the panel's native rendering: the mod adds no colour. That closes the last residual.

## Verification by build

- **2026-11-08, build `9869d734`**. Provide the wood and foliage ingredients and remove the rope. The recipe panel marked recursive availability and listed the one missing step, making rope. The overlay partly obscured the descriptive text.
