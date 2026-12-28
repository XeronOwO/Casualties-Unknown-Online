# Mod configuration needs one extensible BepInEx-backed contract

- Status: In progress
- Priority: High
- Category: Mod API / configuration / host rules
- Source: Owner feedback, 2026-12-27

## Goal

Give Mod authors a consistent way to persist local configuration in BepInEx `.cfg` files and declare host-owned multiplayer rules without confusing the two. The API should provide useful building blocks while allowing each Mod to add controls that fit its own settings.

## Usage and verification plan

A player changes a local preference, restarts and finds the same value, even
when joining someone else's session. A host changes a rule and connected
members see its effect. A late arrival receives the same rule. Leaving the
session restores the member's own hosting defaults. A mod author can register
a simple setting or supply a control suited to a more complex value. One bad
registration must leave other mods usable.

A player can turn recipe availability colors on or off once. Opening or
resetting the game's options must never change that choice. The game must
show only one effective control for these colors. Test both conflicting
values, fresh defaults, live changes and restart. Preserve the player's
unrelated game settings and their unmodded profile.

## Run sheet

- [x] Trace the current stores, public API, built-in settings and authority boundaries.
- [ ] Implement registration, persistence, rule delivery and modular editors.
- [ ] Exercise the built-in and custom paths, document both languages and verify the public contract.

## Storage inventory

- The CUO plugin binds client options, session defaults, diagnostics, transport,
  save preferences and host rules through BepInEx. Client profiles use the
  selected configuration directory. Recipe colors now belong to the same
  local UI section, with one control in CUO preferences.
- The standalone search plugin has its own BepInEx enable switch. Its CUO
  integration must expose that same entry. Rule templates use separate named
  `.cfg` files in the profiles directory and exclude personal preferences.
- Saves, character progress, mod simulation state, account links, bans, grants,
  logs and command history are records of activity or identity. They supply no
  mod configuration defaults.

## Checks so far

- An instruction-level test failed on the game field read before the fix. The
  patched list now calls the same preference as the live row updater. The
  native menu receives a filtered copy and its serialized list is untouched.
- The template checks failed on the previous file format. BepInEx can now
  reopen every saved rule. Empty, extra, duplicate, changed, malformed and
  missing values cannot bypass preview or update the host. The focused
  configuration, patch and crafting run passed 121 tests. Live checks remain
  open for both surfaces.

## Design

The current design reference is [docs/design/game/ui-and-settings.md](../../design/game/ui-and-settings.md).


- Use BepInEx `.cfg` files exclusively for CUO and mod configuration. Inventory each preference from editor to storage and back to its consumers. A native renderer or menu supplies presentation only.
- The earlier default override left recipe colors under the game's settings loader. Drop the override and use CUO's local setting for every recipe list path. The existence of a native option does not justify a storage exception.
- Treat local values as player configuration and multiplayer values as host-owned rules. Rules persist through the host's BepInEx configuration and their active session values are announced to members. A client's similarly named local value must not override a host rule.
- Keep registration and presentation modular. Do not require Mods to adopt one complete predefined settings screen or one fixed set of interactions.
- Provide the controls currently needed by repository Mods, including a toggle, dropdown, slider and text input. Define extension points so a Mod author can add a custom control or editor without changing the framework's built-in control set.
- Register labels, descriptions, bounds, defaults and option values through typed contracts so validation and user-facing explanation travel with each setting.
- Update API documentation, examples, API baselines and tests to describe the final current contract.

## Acceptance

1. Every CUO and mod preference and hosting default has exactly one store, a BepInEx `.cfg` file. No mod preference reads, writes, imports or falls back to the game's options. With conflicting values, opening, resetting and reapplying game options must leave the mod value and its visible effect unchanged.
2. Tests prove local configuration persists on one installation and is not replicated as a session rule.
3. Tests prove host rules persist on the host and reach members through the existing session-authoritative path, with members unable to replace the host's value through their local configuration.
4. Each built-in control validates and renders its registered value correctly. A test Mod can register an additional custom control through the public extension seam without changing core built-in control code.
5. Settings remain usable when a Mod is missing, disabled or supplies an invalid value, with a clear and bounded failure path.
6. Documentation and examples make the distinction between local configuration and host rules explicit and match the shipped API baseline.
