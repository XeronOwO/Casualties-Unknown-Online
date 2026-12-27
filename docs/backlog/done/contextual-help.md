# Help for settings and standalone actions

- Status: Done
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

The host needs to know the consequence before pressing a control.
A member reading the same setting needs the same conditions, even
where the value is read-only. Explain the two independent grant
states on the corresponding actions and state the execution rule
on both sides. Check a real pointer transition over a scroll mask,
moving into and out of the list, changing pages and using controls
afterward. Do not require a click to read help.

The review covers connection and network, the member list and
its two in-game shortcuts, host rules, templates, worlds, local
preferences and sleep controls. Keep routine navigation, clearly
named actions and controls already explained by nearby instructions
quiet. Preserve the active selection, text entry and game input.

- [x] Review relevant controls across screens and roles. Record where help adds useful information and which labels need rewriting.
- [x] Check both languages against actual behavior, including both grant types, revocation, a fresh session, all four switch and grant combinations, and mod compatibility.
- [x] Hover controls near window edges and in scrolling lists. Check readability, placement and dismissal on exit, scroll and navigation. Preserve input, selection and focus.

## Interface review

- Home shows that closing a hosted room affects everyone. Network says
  what the latency button measures. Connection setup, consent and colour,
  language, log and palette choices already have instructions nearby.
- On Admin the switch and personal grant both state the two requirements.
  Grant, revoke, remember and forget have separate outcomes. Only the host
  changes them. The hints distinguish grants saved with a Steam world
  from IP Direct, which restores no individual grants from the archive.
  Remembered grants live on the host and never decide admission.
  Removal and a lasting ban have different consequences.
- In both the editor and member view, 19 of 21 rules explain dependencies,
  scope or timing, including mod admission, access to a teammate's pack,
  respawn priority, rider weight, exit participation and sleep. Pushing
  and the radiation line already say what the switch does. The trader
  setting now names revival. The carrier must remain conscious even when
  a rescue carry accepts a conscious target. Riding has separate rules.
- The template controls distinguish comparing a set from replacing it.
  CUO fields use their own labels without the unrelated prompt from the
  native prefab. World selection names Continue, retention explains when
  old backups expire and confirmation text covers restores and deletion.
- The member list, quick panel and in-world menu describe who will ride
  and who will carry. The trader action now names the revival it requests.
  Direct actions like getting down, expanding the sleep roster, going back
  and ordinary navigation need no extra explanation.

## Evidence

The localized grant checks failed on both catalogs before implementation.
The solution built cleanly and 1,092 focused checks passed. All 948 repository checks and scoped formatting passed. The
[restart exercise](persistent-cheat-grants.md) covers fresh host processes,
both orders of joining and continuing, and the independent grant states.
The [mod comparison](binding-language.md) covers all three join policies.
Those rules and their persistence are unchanged.

Run `contextual-help` on a fresh IP pair. For the template check add
`rule-templates`. Both builds identified as
`0.1.0+ffb7cb9936fc2e6ad3121df40e3cf29a807a8c31-dirty`.
The initial plugin SHA-256 prefix was `8D0ACC242A1A`.
The template workflow passed in both languages with zero overflowing
input hints. A capture showed the first hint background still let
control outlines through. The final pass uses an opaque background
and checks that property with a live pointer.

On the final pair, each client verified 375 patches. Plugin and
adapter SHA-256 prefixes were `D7DEADAD614C` and `2EDAC9B09981`.
In English and Chinese the host and guest read the switch, mod
policy and numeric recovery help. The host also hovered all four
grant actions. Each of 24 readings matched the intended text,
fit on screen and left the pointer clear and selection unchanged.
The nearest target was 25 UI units from the viewport edge. Scroll,
exit and page changes dismissed the hint. At 1280 by 770 the
background hid the dividers beneath both languages.

With the switch off, `give` was unavailable both without and with
a grant. Enabling it admitted the granted member. Removing future
automatic access left current access intact. Revoking the grant
then blocked the member with the switch still on. Both runs had
no warnings or errors during the cases. The remaining controls
were reviewed against the code and existing task evidence. Live testing used IP Direct.
