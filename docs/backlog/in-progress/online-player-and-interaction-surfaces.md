# Online player and teammate actions have unclear ownership

- Status: In progress
- Priority: High
- Category: Online UI / information architecture
- Source: Owner feedback, 2026-12-27

## Player outcome

Players should be able to find the roster, manage session membership when they are the host, and interact with a teammate from a context that fits the task. Each task should have a clear home, and the same roster or action should not be repeated across screens without a concrete user benefit.

## Scope

Review the complete related path across the Players page, the current Management surface, the ban list, the F6 interaction panel, the in-world teammate context menu, and any shared controls or settings that expose those tasks.

Independently establish what each surface enables during ordinary play. Decide whether the F6 panel still serves a distinct task alongside in-world interactions and the full Online window. Retain it only if that task remains useful and its purpose and behavior are clear. If it has no distinct job, retire its controls, setting, documentation and obsolete routes together.

Give member actions, bans, and read-only player information clear and non-duplicated ownership. Preserve host-only authorization, access to every necessary operation, and useful teammate interactions even when the target is off screen. Do not assume that all actions belong on the Players page or move controls merely to reuse an existing surface.

## Player journeys

In a session, open Players to see who is present. A host who wants to change someone's access
can act on that person in the same place, see the result and reverse it. A banned person has
already left, so their entry must remain reachable without an online target. A guest browsing
the same roster sees no host actions. Changes to how the whole game works belong with the rules.

In play, interact with a nearby teammate without leaving the scene. Reach a teammate outside
the view for actions that work at a distance. Keep distance and availability checks for physical
actions. If the target leaves or the task ends, dismiss stale choices without acting on someone
else. Closing or backing out returns control without passing the same click into the world.

## Run sheet

- [x] Compare every entry point with these journeys, including off-screen targets and departed members.
- [x] Assign tasks to the appropriate UI, retain permissions and remove redundant routes.
- [x] Update related texts, controls, documentation and regression coverage.
- [ ] Exercise the changed paths on both sides, check the scope and record results.

## Design

The previous Players and Management pages both listed the same people. Only the latter showed
permissions. The keyboard panel repeated nearby actions but also selected teammates outside the
camera view and offered spectator controls. Removing just the key would strand those tasks.

The [earlier roster decision](../done/player-page-information-only.md) reserves physical actions
for the world. A proposed expandable interaction row would have recreated that problem. Keep
Players for identities, connection state, the guest's own announced grant and host-only access
management, including existing bans. The rules page describes the session.

Right-click a body or its displayed name or direction marker for the same teammate menu. The
marker follows the final displayed position even when multiple labels move apart. Preserve
item pickup priority, sight checks and host validation. Bind actions to the named member and
dismiss them on departure. Keep the rider, sleep and spectator controls on their own HUDs.
Retire the separate panel, automatic nearest-player fallback, key binding and startup hint.

The current design reference is [docs/design/surfaces/member-menu.md](../../design/surfaces/member-menu.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

## Acceptance

1. Inventory each related entry point and map the distinct tasks, user roles, and relevant session states before changing the UI.
2. Record the chosen task flow and why each remaining surface is needed. The decision must compare the F6 panel with the context menu and full window using the actual player tasks.
3. A player can find the roster without confusing it with host controls. A host can manage members and bans through one clearly owned path with no repeated roster or duplicate action path lacking a distinct purpose.
4. A player can still complete each retained teammate interaction through its natural context, including relevant off-screen and unavailable-target states.
5. Exercise entry, use, exit, and return for each changed surface in representative live UI contexts. Verify host-only operations remain unavailable to other members.
6. Remove any retired hotkey, setting, localization, documentation and registration routes, and add regressions for the selected ownership boundaries.

## Verification

The initial five roster and authority regressions failed against the old surfaces. After integration,
702 focused UI and input checks passed. The full solution built with zero warnings and errors.
All 8,428 functional tests and 948 normative checks passed, as did full format verification. Removal
of the separate panel retires its automatic target selection and panel-specific layout tests. The
remaining checks cover roster order, identity, authority, visibility, input capture and the world
marker's member identity. Live interactions and visuals remain to be checked.
