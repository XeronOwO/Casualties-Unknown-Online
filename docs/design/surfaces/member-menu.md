# Member menu: what a teammate offers

The menu a player opens on a teammate, and the actions it offers.

## What the player does

Right-click a visible teammate with an empty pointer. An item already being dragged
uses the [two-panel wheel](drag-cue.md). A single target has a heading. For
overlapping bodies, a white mark identifies the selected name. The nearest body
starts selected. Click a different name to change the target.

Use the roster to distinguish duplicate names, even if only one of the players
is under the pointer. Put a number sign and enough trailing decimal digits to be
unique before the name, so truncation preserves the number. Keep unique names
plain. Apply the same order on the wheel, in the roster, in the opened view and
on world labels. A name button's hover text gives the full ID for duplicates.
Use one translucent black backdrop, white text and a faint hover fill. Reserve
space for the selection mark so switching never moves the text. The minimum
width is 200 canvas units. Each action has a 31-unit hit area, including empty
space to either side. Measure long labels and keep the column inside the viewport.
Using an action closes the menu. Click outside to cancel. The Online window's Players page
lists people and permissions. It has no gameplay buttons.

## What it is

CUO draws this menu on the game's canvas. It shares item priority with native pickup
(`PlayerCamera.TryPickupFromWorld`) and uses the game's own medical and backpack views.

## Rules and states

- Online controls and native tasks keep their inputs. When a pickup or an item label owns a
  right-click, even a teammate standing behind it cannot open the menu.
- Nameplates and edge arrows are location hints. They carry no actions. Lift the name above
  the visible pose when the head or a raised limb would otherwise cover the label. Keep the
  label within the viewport near the top edge.
- The hit test uses the on-screen bounds of rendered limbs from the current pose and zoom. It
  clips those bounds to the viewport. Overlap resolves to the body whose bounds center is nearest
  the click, with peer ID breaking ties. Only players under the original click can be selected.
  The menu closes when the selected player leaves. A different teammate cannot inherit the old
  action even when the roster or available actions change between a press and a release.
- Check the visible body and line of sight before opening, while the menu remains open
  and on selection. Physical actions retain their access checks. Spectating never goes
  through the teammate menu. A teammate with no available action gets an explanation.
- The backpack owns item transfers even when a teammate is unconscious or dead. Opening
  the world menu offers a single backpack entry when permitted. Its size and actions are
  independent of how many items the teammate holds. A carrier may put a rider down here.
- The [spectator HUD](../mechanics/spectator.md) offers watching, switching targets,
  leaving observation and permitted free flight during play. An awake rider can get down from the
  [riding HUD](../mechanics/carry.md), which fits the button to the carrier's name. Sleep and wake controls stay on the sleep HUD. None of these tasks requires opening the Online window.

## Refusals

| Condition | The player reads |
|---|---|
| the target left the world while the menu was open | the menu closes; no action is sent |
| an action is refused after the pick | the status line carries the refusal |

## Who judges

Opening the menu is a client-side decision about what the player is pointing at. Every action the menu offers is judged by
its own surface's rules once picked.

## What travels

Nothing for the menu itself; a picked action travels as that action's own request.

## What the player sees and hears

A compact menu at the pointer, titled with the player's name, with the applicable actions listed.

## Records

[Player actions and membership](../../backlog/done/online-player-and-interaction-surfaces.md)
covers the shared menu and roster. See also [pickup priority](../../backlog/done/context-menu-does-not-block-the-pointer.md)
and [medical visibility](../../backlog/done/remote-context-menu-medical-visible-when-target-not-visible.md).

## Gaps

These checks cover mouse interaction. Controller input remains unverified.
