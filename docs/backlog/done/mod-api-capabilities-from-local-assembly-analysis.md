# Reusable Mod API capabilities need a grounded capability review

- Status: Done
- Priority: High
- Category: Mod API / author experience
- Source: Owner feedback, 2026-12-27

## Goal

Use dnSpyEx to inspect locally available compiled Mod assemblies and identify reusable capabilities that CUO should expose to future Mod authors. Implement the worthwhile framework APIs that emerge from the analysis without porting or implementing any analyzed Mod.

## Run sheet

- [x] Inspect the available binaries as data, never as executable plugins.
- [x] Trace each relevant extension against existing CUO support, including ownership and lifetime.
- [x] Implement selected reusable contracts with failure and lifecycle coverage.
- [x] Update both author guides, verify the solution and check the delivery for source-specific details.

## Author and player checks

An author should be able to reuse a common capability without duplicating
the native binding, persistence or multiplayer checks. For each proposed
contract, identify what is local, which side can change shared state, what
a late joiner sees and what must stop on unload. A player with no such
extension installed should see no additional controls or gameplay effects.
Review the supported scenarios and failure paths before closing.

## Scope

1. Follow each candidate behavior from its entry point through game calls, saved state, callbacks, assets and multiplayer-sensitive effects.
2. For each candidate, identify the author need, repeated or framework-owned plumbing, required authority and lifecycle, and a public contract that fits CUO's architecture.
3. Distinguish general capabilities from behavior tightly coupled to one Mod. Implement the selected general capabilities with focused tests and author-facing documentation. Record a concise reason when a plausible candidate is intentionally not exposed.
4. Do not copy decompiled implementation code, reproduce Mod-specific assets or content, or build a CUO version of an analyzed Mod.
5. Keep source paths, package identities and package-specific implementation details out of tracked tickets, examples, commits, evidence and published documentation. Track only the generic capability and contract decisions needed by CUO authors.

## Capability decisions

| Need | Decision and boundary |
| --- | --- |
| Register commands, item and recipe definitions, names and tool qualities | Use the existing owner-scoped registrations and localization tables. The binder admits shared content after discovery. Console policy already routes authoritative mutations. |
| Make the same content available in loot, at a merchant, on a building or after loading a save | Use the item and building providers, typed drop sources and host spawn APIs. Inventory prices, stock changes and purchases belong to the existing authoritative paths. Adding a second prefab registry would split save and join identity. |
| Draw an original item, recipe, worn part, fill mask, tile or status indicator | Expose a common embedded PNG reference and a static base item sprite. Resolve the declaring mod's resources locally. The runtime template supplies the item and crafting art, including restored instances. A template or native icon remains usable when optional art fails. |
| Equip gear, store batteries and liquids, affect a limb or body, show a status | Reuse the existing behavior declarations, item actions, liquid effects, building runtime, status transport and moodle projection. Keep rules for individual attacks, enemies, skills and movement in the mod. Do not give clients a second way to decide hits or damage. |
| Persist private or shared progress and per-instance values | Use configuration, session state, world state and item data with their existing ownership and restore policies. A general file or type loader would bypass those boundaries. |
| Drive custom menus, key handling and audiovisual feedback | Use UI panels, config editors and declared native bindings. Defer global hotkeys, arbitrary audio, bundles and camera passes until there are defined focus, mixing, rendering and unload semantics. A raw update or collision callback would also duplicate authority checks. |
| Place content or react to changes in the world | Use placement, generation declarations, game state and session events. Defer arbitrary generation-stage callbacks until ordering and reproducibility can be guaranteed across peers. |

A mod author can package one named PNG in the assembly that declares the mod.
A player sees its base art on a crafted item, in the recipe list and on another
player's instance. Missing art must leave the item usable. Both peers resolve
their own assets without transferring pixels or changing saves. A tile with
embedded art needs a native fallback and an independent grid or empty collider
so the availability of a local image cannot decide collision. Verify ownership,
invalid input, cleanup and both peers' rendered sprite bindings.

## Design

The current design reference is [docs/design/cross-cutting/surface-composition.md](../../design/cross-cutting/surface-composition.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

## Implementation and checks

The mod entry type supplies the assembly for both declaration scanning and
explicit registration. A PNG reference carries a logical name and a scale.
The adapter bounds each image before decoding, reuses textures at multiple
scales, preserves authored visual fields on cloned templates and releases
owned objects when providers are disposed. Native paths still use the game
loader. Recipe previews now consult the injected template before falling
back to a missing-image placeholder.

The Release build and all 8,511 functional tests passed. The focused rerun
passed 98 tests and all 949 normative checks passed after shortening the
index entry and simplifying type names. Tests include name and dimension
checks, registering-assembly ownership, tile collision rules and disposal.
Both languages cover the API and include a working declaration. The example
mod supplies its own original dressing image for a two-peer check.

## Acceptance

1. The local assemblies are examined with dnSpyEx, and a complete set of relevant candidate capabilities is traced far enough to assess reusability, authority, persistence and lifecycle.
2. Each candidate receives an evidence-based decision to expose, defer or decline. The decision record contains no package name, local path or identifying details.
3. Every selected API is implemented as a reusable Mod contract, with tests that cover its normal use and relevant failure or lifecycle path.
4. API documentation and examples explain how an independent Mod author uses the new contract. No analyzed Mod is migrated, ported or implemented as part of this work.

## Verification and scope review

On 2026-12-28, Pinyin with Acceptance at
`0.1.0+762a8029e2105ff067735e7be1d8056f20c4e332` matched all 62 deployed
files. Both owned Direct IP clients verified 376 patch targets.
`settings-page` passed in 13.0 s. In `sample-mod` (5.9 s) both peers
read the recipe's embedded dressing sprite at 16 pixels per unit with point
filtering. The item on the host body used the same sprite and its limb action
still worked. All 25 client configuration files retained their names,
contents and modification times. The solution format check passed.

Repeat with a verified Pinyin Acceptance deployment and the owned
`settings-page,sample-mod` suite. Inspect both example panel readings and
the granted item. This covers the live item and recipe bindings, not
every animation or wearable in a running game. Tile policy and lifecycle
checks ran in the test process. The guest lacked Steam initialization and
reported four untracked world objects during setup, before either scenario.
The run establishes no Steam or world custody result. The Debug test
assembly copy was denied by the local file system. The complete test run
used Release, while the live deployment built the Debug plugin targets.

The review produced reusable content and image contracts, documented
alternatives, and an independent example. No external implementation,
assets, local source details or additional gameplay were delivered.
