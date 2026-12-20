# Crafting availability at a glance

- Status: Todo
- Priority: Low
- Source: 2026-12-20 follow-up. Schedule after the multiplayer playtest fixes.

## Design

Use the recipe checks in [crafting](../../design/mechanics/crafting.md)
(`docs/design/mechanics/crafting.md`). The frame is local presentation.

## Scope

Tint the native recipe frame bright green when the local player can craft the
recipe and dark red otherwise. Enable this by default, with a local switch to
restore the original colors. Use the game's actual availability decision;
do not duplicate its rules or change costs, interaction or network state.
Choose between the built-in UI and a CUO extension after inspecting the hook.

## Verification

Check both colors against the actual craft action, including changes after
pickup, crafting, inventory loss, switching categories and reusing a row.
Verify hover, selection, disabled states, reopening, turning the switch off
and restoring the setting on restart. Capture the visible result in-game.
