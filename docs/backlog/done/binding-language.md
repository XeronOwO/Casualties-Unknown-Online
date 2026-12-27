# Clearer binding wording

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 7

## Design

[Localization](../../design/cross-cutting/localization.md) in `docs/design/cross-cutting/localization.md`.

## Expected outcome

Replace the technical name with a label that explains what changes for players. Use the [hover help](../in-progress/contextual-help.md) to explain the consequences in more detail. The label must make sense on its own.

## Player journey

Before changing the setting, a host should be able to tell what it
affects and predict the result of each available choice. A guest who
encounters a restriction should understand what happened and what they
can do next. The label must work without a pointer. Hovering can explain
when the check applies and its consequences without covering the choice
or changing it. Check the visible and saved values and the relevant
feedback in both languages.

## Run sheet

- [x] Review the label, description, alternatives and related messages in both languages.
- [x] Check fit and compare each stated outcome with actual behavior.

## Decision

The rule compares what each copy of a shared mod declares it uses in
the game. This happens when someone joins. One missing declaration
counts as a difference. The label now names the difference and the
choices say whether to let the player join, admit and log the difference,
or block the join. Hovering on either side explains the comparison and
where the host can find the warning. Stored values remain `allow`, `warn`
and `require`, with `warn` as the default.

Previously a strict refusal told the guest to match the set of installed
mods even when both copies were present. The host now sends `ModBinding`
as refusal dimension 7, with the mod ID and both declarations. An empty
value represents a missing declaration. The guest translates this into
a specific explanation with advice to compare installations. The message
layout and protocol version are unchanged. The wire baseline, coverage
matrix, configuration guide and networking reference reflect this change.

## Evidence on 2026-12-26 UTC

Three focused checks failed on the former wording and refusal reason.
The solution built, 1,177 focused tests and 8,341 functional tests passed.
After simplifying an enum reference, all 948 gates and the solution format
check passed. The formatter reported a workspace loading warning.
`ModHandshakeTests` confirmed that the guest received the mod name and
both values through its status channel. `HandshakeModAdmissionTests`
checked both languages including a missing declaration. The three
admission policies were exercised with controlled mod lists in tests.

Run `mod-join-rule` with a fresh direct IP pair. Both clients loaded
`0.1.0+96b9417c65f409b7a6022c2b3f714b9059e6c3c5-dirty` with 375 verified
patches. The plugin and runtime SHA-256 prefixes were `12546AE8A62C`
and `7B743924D633`. Shared setup took 37.8 s. The case passed in 17.3 s
with no warnings or errors during that case.

In English and Chinese the host chose all three options. The displayed
and saved choices agreed. The guest saw all three changes without an
editor. The labels, selected options and read-only values fit. On each
side a virtual pointer displayed the localized explanation inside the
window without intercepting clicks or changing the rule. Moving away
dismissed it. Captures showed the changed value with Reset for the
host and the original default beside the value for the guest. Both
languages and the host rule were restored. The live pair used matching
mods, so the refusal itself was checked in tests.
