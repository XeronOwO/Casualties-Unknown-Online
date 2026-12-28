# Crafting availability at a glance

- Status: Done
- Priority: Low
- Source: 2026-12-20 follow-up. Schedule after the multiplayer playtest fixes.

## Design

Use the recipe checks in [crafting](../../design/mechanics/crafting.md)
(`docs/design/mechanics/crafting.md`). The frame is local presentation.

## Scope

The game already colors the recipe frame and name according to ingredient
availability. The missing behavior was keeping an open list and the selected
ingredient checklist current. CUO handles that refresh without changing
the game's option, default, crafting costs, input or network state.

## Ownership correction

The original plan assumed a new default was needed. The game itself declares
`clearerrecipes` under Game and ships it off. Commit `91a559a76` only changed
the fresh default. Commit `50f13d29b` added live updates. The later attempt
to move the original preference to BepInEx was withdrawn. The observations
below describe the builds tested at the time.

## Verification

Check both colors against the actual craft action, including changes after
pickup, crafting, inventory loss, switching categories and reusing a row.
Verify hover, selection, disabled states, reopening, turning the switch off
and restoring the setting on restart. Capture the visible result in-game.

## Interaction decision · 2026-12-24

A player opens the native craft screen to choose a recipe while collecting,
losing or sharing materials. They need to see which row they can use now,
keep their place while comparing ingredients and get the same answer when
they press Craft. The current assembly (5F6C7BB747CD) builds and sorts the
list on open, category/filter changes and crafting. It only colors each row
once. Inventory and nearby-item changes can leave that row stale.

Keep the game's existing color option, label and frame. A second panel would
cover the recipe list. Rebuilding on a timer would discard focus, tooltips
and item filters. Bind each native row to the exact recipe used by its click
listener, including same-name variants. Check visible rows and the selection
at a bounded interval while open, using the game's ingredient check. Repaint
the frame and name together, refreshing selected ingredients on a change.
Keep the native intelligence, output, hover, disabled and click behavior.
Leave selection, order and scroll position alone until a native rebuild.
Closing suspends checks. Reopening or changing categories binds the new rows.
If the binding point changes, keep the native rendering and crafting path.

At that point, `91a559a76` enabled contrast on fresh profiles. Saved local choices
win on launch. Off uses native white/gray. Verify the visible and selected
row against withdrawal, pickup, denial and successful consumption in one
open session, then compare rebuilt rows and a saved choice loaded by the
game. No player settings file is to be written during acceptance.

## Implementation checkpoint

The adapter now binds the actual recipe used by the button and follows its
native row until destruction. The local choice, intelligence risk and output
icon keep their native owners. All 56 focused default, binding, palette and
crafting checks passed. The first owned launch applied the saved off choice
over the fresh on default and restored it on reload. Its first material slot
was occupied. The acceptance case now clears both test slots in the owned
world before checking live pickup, denial, consumption and category changes.

## Interaction refinement

Owned frames 048 and 051 show one and two ingredient checks for the selected
rope. A partial transition from zero to one ingredient also needs a new
checkmark although the row stays red. Compare the native selected detail
when still incomplete. The scroll view showed 13 rows but Unity's renderer
flag left all 20 active. Use the viewport to skip clipped rows and check
them on return. The interrupted row at the bottom is tracked separately in
[passive notices](../done/hud-notices-over-native-panels.md).

## Verification · 2026-12-25 local time

- Solution build clean. All 56 focused tests passed. Both owned clients
  verified 367 patch targets on build `0.1.0+cbd408106-dirty`, Game Adapter
  SHA-256 `6E99143B9785A5F91CC6600996E34FA5BD91C0A66F6E82127389484C2946C8CA`.
  The final `craft-frames` case passed in 6.6 seconds after setup.
- At 1280×770 the visible 13 of 20 material rows had zero mismatches.
  The same rope row (-83184) changed from dark red to bright green after
  pickup and back to red after withdrawal. The disabled button stayed
  disabled and ignored a click. Hover and subsequent selection worked
  after enabling it. The output and intelligence colors stayed unchanged.
- The checklist followed one, zero and one matches on the same red row.
  Craft with one ingredient refused without producing anything. Two foliage
  made one rope and returned to red. The Medicine and Materials categories
  created fresh rows. Closing and reopening showed spent materials.
- Both the game's initial load and reload applied the saved off choice
  over the new-profile on default. White and gray replaced green and red
  without rebuilding the row. The settings file hash stayed unchanged.
  The run exercised the host's local panel with a guest connected. It
  used Unity button events and never changed the desktop pointer.
