# Remove the dune mode command

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Issue 11

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

The special mode has no clear ordinary play purpose and cannot be turned off through the command. Remove `dunemode` from multiplayer command access. Preserve ordinary Dune character gameplay.

## Playing online

A host or member can look up available commands, type into either
console and use a saved binding without starting a permanent visual
effect. A leftover command should give ordinary unknown-command
feedback. Choosing Dune as a character should still work on either
peer. Leave solo play and other local commands unchanged.

## Observations on `97b841330`

The two peers reported 17 Unity errors involving the missing main texture property and 11 stencil warnings for the Dune material. Native DuneMode.Update assigns this material to randomly selected renderers and UI objects. Check entry through native command fallback as well as the online catalog.

## Run sheet

- [x] Check dispatch, fallback, help, suggestions and all aliases for host and guest.
- [x] Verify the retired action is unreachable and independent character features still work.

## Result on 2026-12-26 UTC

Removed the online handler, the adapter action, both translations and
the command's help and suggestions. The native editor lists matches,
completes a word and describes a finished word through three different
lookups. All three hide the command during a session. The original
registry stays intact for solo play and to prevent a custom alias from
taking the name. An existing effect started outside a session still
lasts until restart.

The 48-command native inventory has no fixed alias for this entry.
`ConsoleScript.RunCommandString` expands saved aliases and repeats into
`TryExecuteCommand`, the same entry used by binds. Both the fixed word
and a configured alias with that spelling are denied native execution.
Two regression cases failed before the change. The solution built with
no warnings, 728 focused tests and 948 normative checks passed. Scoped
format verification passed with a workspace load warning.

Run `retired-command` on a fresh owned direct IP pair. Both clients ran
`0.1.0+c293e722c02cc9352b21d4b4857baa71cbfec584-dirty` with 375 verified
patches. Adapter and runtime SHA-256 prefixes were `4F36B9FC9E35` and
`124F95758E51`. Shared setup took 3.4 s and the case took 31.6 s.
Each client logged one warning for the example consumable and no errors.

- Host and granted guest both got unknown-command feedback for the
  slash command, help lookup, mixed-case native entry and native repeat.
  Neither launched the visual effect. Alias routing and denied guests
  were checked in code. No saved key bindings were changed.
- Both native registries still contained the solo definition. Neither
  editor offered a match, Tab result or argument description. Both
  could still complete `spawncategory`.
- The host selected Dune and saw Milky. The guest chose Milky and saw
  Dune. Both selections persisted through the command attempts.
