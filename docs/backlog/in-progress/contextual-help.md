# Help for settings and standalone actions

- Status: In progress
- Priority: Medium
- Playtest: 2026-12-26 / Additional interface feedback

## Design

[Settings](../../design/game/ui-and-settings.md) in `docs/design/game/ui-and-settings.md` and
[permissions](../../design/cross-cutting/permissions-and-commands.md).

## Expected outcome

Players can understand a setting or action before changing anything. Review the
Online interface for label and value pairs, standalone buttons and similar compact
controls whose consequences, prerequisites or duration are hard to infer. Offer
brief hover help where it answers a real question. Leave self-explanatory actions
alone. Keep the visible wording clear even when no hint is open.

Explain at both the member cheat switch and the individual grant action that
a member can run cheat commands only when the host allows member cheats and
that member holds a grant. Explain how a current grant differs from a remembered
grant, when each takes effect, what revoking each changes and what persists
across sessions. Keep joining and reconnecting distinct from command access.

Pair a plain-language name for the mod compatibility setting with an explanation
of its practical effect. The wording change remains part of the separate label
review even if the tooltip is available first.

The [source review checklist](../../../src/AGENTS.md) applies the same decision
to future settings and actions. Audit the existing interface separately.

## Run sheet

- [ ] Review relevant controls across screens and roles. Record where help adds useful information and which labels need rewriting.
- [ ] Check both languages against actual behavior, including both grant types, revocation, a fresh session, all four switch and grant combinations, and mod compatibility.
- [ ] Hover controls near window edges and in scrolling lists. Check readability, placement and dismissal on exit, scroll and navigation. Preserve input, selection and focus.
