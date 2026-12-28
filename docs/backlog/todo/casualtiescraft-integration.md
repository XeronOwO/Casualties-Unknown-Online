# Migrate CasualtiesCraft to the CUO mod framework

- Status: Todo
- Priority: Medium
- Category: Mod integration

## Outcome

Players can install CasualtiesCraft as a separate CUO mod, use its features in a shared
world and retain their progress across joins and saves. Keep the project under `src/`
with a clear boundary so it can move to its own repository later. No split is scheduled.

## Design

Apply `docs/design/mechanics/crafting.md` to the new content. The crafter spends
materials once and both peers see the same result through the ordinary game controls.

## Scope and acceptance

- Inventory the original features, content, configuration, resources, commands and
  dependencies. Map each to a CUO implementation and a check. Identify any unresolved
  feature explicitly. Keep reusable framework changes separate from mod-specific behavior.
- Preserve original authorship in a notice scoped to the imported project. Check the
  license grant and redistribution rights for source, assets and dependencies before
  publication. Carry notices into distributions. Exclude IDE data, binaries from local
  builds, local paths and unrelated files.
- Use the public mod surfaces for registration, discovery and local configuration.
  Keep shared outcomes authoritative and reconcile late joins, reconnects and restores.
  Verify that the base game and other mods still work without this mod.
- Build the project, exercise representative recipes and interactions on both peers,
  check persistence, activation and compatibility, and document installation and limits.
