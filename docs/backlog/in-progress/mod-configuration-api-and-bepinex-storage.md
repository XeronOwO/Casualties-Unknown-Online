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

## Run sheet

- [ ] Trace the current stores, public API, built-in settings and authority boundaries.
- [ ] Implement registration, persistence, rule delivery and modular editors.
- [ ] Exercise the built-in and custom paths, document both languages and verify the public contract.

## Design

The current design reference is [docs/design/game/ui-and-settings.md](../../design/game/ui-and-settings.md).


- Use BepInEx configuration storage for CUO and its Mods. Inventory current setting stores and remove duplicate CUO-owned persistence paths as they are brought under the common contract.
- Treat local values as player configuration and multiplayer values as host-owned rules. Rules persist through the host's BepInEx configuration and their active session values are announced to members. A client's similarly named local value must not override a host rule.
- Keep registration and presentation modular. Do not require Mods to adopt one complete predefined settings screen or one fixed set of interactions.
- Provide the controls currently needed by repository Mods, including a toggle, dropdown, slider and text input. Define extension points so a Mod author can add a custom control or editor without changing the framework's built-in control set.
- Register labels, descriptions, bounds, defaults and option values through typed contracts so validation and user-facing explanation travel with each setting.
- Update API documentation, examples, API baselines and tests to describe the final current contract.

## Acceptance

1. Every CUO-owned persisted setting is inventoried and has one authoritative BepInEx-backed store. Any retained native-game setting is a deliberate, documented boundary rather than an accidental duplicate.
2. Tests prove local configuration persists on one installation and is not replicated as a session rule.
3. Tests prove host rules persist on the host and reach members through the existing session-authoritative path, with members unable to replace the host's value through their local configuration.
4. Each built-in control validates and renders its registered value correctly. A test Mod can register an additional custom control through the public extension seam without changing core built-in control code.
5. Settings remain usable when a Mod is missing, disabled or supplies an invalid value, with a clear and bounded failure path.
6. Documentation and examples make the distinction between local configuration and host rules explicit and match the shipped API baseline.
