# Console editing

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Cases 12, 34, 46

## Design

Keep selector navigation, substring matches and usage hints stable.

See [`docs/design/surfaces/command-overlay.md`](../../design/surfaces/command-overlay.md).

## Run sheet

- [ ] **12** — Commit @a with Tab in give. At that cursor position offer only the opening bracket for selector filters. Down must select it without moving it away or reopening the list of selector bases. Check incomplete input, editing back, subsequent arguments and other selectors.

- [ ] **34** — Keep usage visible as arguments become complete, including the blue blood volume change before and after entering a number. Check built-in and mod commands.

- [ ] **46** — Match either chip or jam inside the chipjammer item name. Exercise qualified and unqualified input across registries while retaining unambiguous insertion.
