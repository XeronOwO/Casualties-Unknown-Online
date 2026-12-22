# Use the full namespace for content identifiers

- Status: Todo
- Priority: Medium
- Source: User request, 2026-12-22.

## Desired behavior

The canonical namespace for CUO-owned content identifiers is
`casualties_unknown`. Replace the short `cu` namespace wherever it identifies
game or mod content. Include items, blocks and every other namespaced content
kind found during the audit. Preserve each identifier's local name unless a
separate reason to rename it is recorded.

The project has not been released. This work does not require compatibility
aliases, old-save migration or old-protocol support.

## Scope and acceptance

1. Inventory namespaced content identifiers in source, registration and
   catalogue data, assets, generated resources, commands, saved content
   references and the public Mod API. Distinguish content IDs from unrelated
   uses of the text `cu`.
2. Change every CUO-owned content namespace from `cu` to
   `casualties_unknown`, including item and block IDs and any additional
   content namespaces discovered by the inventory. Keep the local identifier
   stable unless separately justified.
3. Update all definitions, lookups, references, examples, developer
   documentation and tests that use the changed content IDs. Ensure no
   canonical CUO content ID remains under `cu`.
4. Verify registry resolution and affected content behavior, run the relevant
   test suites and repository checks, and record the inventory and results.

## Design

Read [console mechanics](../../design/mechanics/console.md)
(`docs/design/mechanics/console.md`) and the [command overlay resource-ID
rules](../../design/surfaces/command-overlay.md)
(`docs/design/surfaces/command-overlay.md`) for the current namespaced
resource-location contract and its display and completion behavior.

## Verification

Not started.
