# Online player and teammate actions have unclear ownership

- Status: Todo
- Priority: High
- Category: Online UI / information architecture
- Source: Owner feedback, 2026-12-27

## Player outcome

Players should be able to find the roster, manage session membership when they are the host, and interact with a teammate from a context that fits the task. Each task should have a clear home, and the same roster or action should not be repeated across screens without a concrete user benefit.

## Scope

Review the complete related path across the Players page, the current Management surface, the ban list, the F6 interaction panel, the in-world teammate context menu, and any shared controls or settings that expose those tasks.

Independently establish what each surface enables during ordinary play. Decide whether the F6 panel still serves a distinct task alongside in-world interactions and the full Online window. Retain it only if that task remains useful and its purpose and behavior are clear. If it has no distinct job, retire its controls, setting, documentation and obsolete routes together.

Give member actions, bans, and read-only player information clear and non-duplicated ownership. Preserve host-only authorization, access to every necessary operation, and useful teammate interactions even when the target is off screen. Do not assume that all actions belong on the Players page or move controls merely to reuse an existing surface.

## Design

The current design reference is [docs/design/surfaces/member-menu.md](../../design/surfaces/member-menu.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

## Acceptance

1. Inventory each related entry point and map the distinct tasks, user roles, and relevant session states before changing the UI.
2. Record the chosen task flow and why each remaining surface is needed. The decision must compare the F6 panel with the context menu and full window using the actual player tasks.
3. A player can find the roster without confusing it with host controls. A host can manage members and bans through one clearly owned path with no repeated roster or duplicate action path lacking a distinct purpose.
4. A player can still complete each retained teammate interaction through its natural context, including relevant off-screen and unavailable-target states.
5. Exercise entry, use, exit, and return for each changed surface in representative live UI contexts. Verify host-only operations remain unavailable to other members.
6. Remove any retired hotkey, setting, localization, documentation and registration routes, and add regressions for the selected ownership boundaries.
