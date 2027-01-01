# Console editing

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 12, 34, 46

## Design

Keep selector navigation, substring matches and usage hints stable.

See [`docs/design/surfaces/command-overlay.md`](../../design/surfaces/command-overlay.md).

## Player outcome

Someone entering a command for the first time can tell what belongs
next and see how a finished command will be used. An incomplete target
offers choices. After accepting a selector, the only continuation at
its end is the optional filter bracket. A key press or click acts on
the row in view. Opening a filter is optional. Space starts the next
argument and Enter can still submit a complete command. Editing back
restores the relevant alternatives. History remains available outside
an active choice.

A remembered fragment can find an item even when it occurs in the
middle of its name. Prefer more precise matches and insert the full
qualified ID. A player checking the last argument should still see
the command syntax, including when the value has no suggestions.
The same editing rules apply to built-in and mod commands.

## Run sheet

- [x] **12** — Commit @a with Tab in give. At that cursor position offer only the opening bracket for selector filters. Down must select it without moving it away or reopening the list of selector bases. Check incomplete input, editing back, subsequent arguments and other selectors.

- [x] **34** — Keep usage visible as arguments become complete, including the blue blood volume change before and after entering a number. Check built-in and mod commands.

- [x] **46** — Match either chip or jam inside the chipjammer item name. Exercise qualified and unqualified input across registries while retaining unambiguous insertion.

## Verification

Sixteen checks reproduced the old editing behavior. All 1,156 focused
checks now pass. Direction keys preview a fixed set of selector bases.
Committing a base clears that set. A complete selector supplies one
continuation through the same provider for keyboard and pointer input.
The resource catalog orders prefixes before substrings, limits explicit
namespace searches and still runs extension stages. The hint retains
the registered syntax for valid values, including numeric arguments.

Run `console-completion` with a fresh Direct IP pair and Casualties Craft.
Both clients verified 61 files and 388 patches on Release acceptance
build `0.1.0+bc1b2bb26df272e196b984f62988c25f7f22d29f-dirty`.
SHA-256 prefixes matched for the plugin (`19CE07166543`), adapter
(`6D5C67C80D15`) and runtime (`9BED32DB900F`).

- The host accepted `@a` in give. One bracket row was drawn. Down
  stayed on row zero and Tab opened the filter keys. The English
  and Chinese overlays placed the syntax above that single row
  without obscuring the input. Both clients completed filter values.
- The same usage remained visible before and after typing one for
  give and the installed blue blood volume command. Both `jam` and
  `casualties_craft:jam` inserted `casualties_craft:chipjammer`.
  The add-on's command names and target syntax have a separate
  [work item](../todo/craft-command-contract.md).
- The original route check expected two retired commands to remain
  available. The corrected check accounted for all 48 native entries,
  including 16 local utilities and exactly two retired commands.
  The case also checked scrolling, hover, native permission and cleanup.
- One automatic profile during the scripted run contained 36 main
  thread samples, 20 in evaluation of acceptance scripts and one in
  console history layout. It provides no measure of ordinary play.

Release build and format verification passed, along with all 8,997
functional tests and 1,010 normative checks.
