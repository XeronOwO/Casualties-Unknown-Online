# Member menu: what a teammate offers

The menu a player opens on a teammate, and the actions it offers.

## What the player does

Right-click a teammate, their name above their head or their arrow or label at the edge of the
screen. The same menu opens at the pointer and names the selected teammate. For overlapping
bodies select the intended player from the candidate rows. Duplicate names include a peer ID.
Select an action to use it and close the menu. Click outside to cancel. The Online window's
Players page lists people and permissions. It has no gameplay buttons.

## What it is

CUO draws this menu on the game's canvas. It shares item priority with native pickup
(`PlayerCamera.TryPickupFromWorld`) and uses the game's own medical and backpack views.

## Rules and states

- Online controls and native tasks keep their inputs. When a pickup or an item label owns a
  right-click, even a teammate standing behind it cannot open the menu.
- A displayed teammate label or edge arrow identifies its owner directly. The view checks the
  final positions after scaling and edge collision avoidance. Pings and hidden markers carry no
  selectable target. Labels remain transparent to ordinary pointer events.
- Otherwise the body picker ranks candidates within 48 screen pixels by distance, breaking ties
  by peer ID. Changing the selected row is explicit. The current target leaving closes the menu.
  A different teammate cannot inherit the old action even when the roster or available actions
  change between a press and a release.
- A marker only identifies a player. Medical care, backpack access, carrying, pushing and taking
  items still require their ordinary visibility and gameplay checks. Recruiting and spectating
  use their own eligibility. A teammate with no available action gets an explanation.
- Watching, switching targets, leaving observation and permitted free flight remain available
  during play. A rider can get down from the riding HUD. Sleep and wake controls stay on the
  sleep HUD. None of these tasks requires opening the Online window.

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

[Player actions and membership](../../backlog/in-progress/online-player-and-interaction-surfaces.md)
covers the shared menu and roster. See also [pickup priority](../../backlog/done/context-menu-does-not-block-the-pointer.md)
and [medical visibility](../../backlog/done/remote-context-menu-medical-visible-when-target-not-visible.md).

## Gaps

Input here describes mouse interaction. Controller support for selecting an edge marker has
not been verified.
