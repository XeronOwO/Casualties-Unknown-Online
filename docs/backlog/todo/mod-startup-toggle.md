# Choose which mods load on startup

- Status: Todo
- Priority: Medium
- Category: Mod management

## Player outcome

From the Mods tab, players can enable or disable an installed mod and see when the choice
will take effect. The running game and any current session keep their original set of mods.
A disabled mod remains easy to find, identify and turn back on.

## Design

Extend the local catalog in `docs/design/game/ui-and-settings.md`. Both the main
and pause menus should show the same next-launch choice without changing host rules.

## Decisions and acceptance

- Keep the choice local and persistent in BepInEx configuration. Leave installed mods
  enabled by default. The framework must remain available to manage disabled mods.
- Show the current state, the requested state and a localized restart reminder when they
  differ. Reversing a pending change clears its reminder. Preserve search, links, back
  navigation and access to settings where available.
- Apply the choice before a mod can register patches, commands, configuration editors,
  content or network features. Keep search and discovery independent from activation.
  Do not run disabled code to populate a row. Explain any dependency or join conflict.
- Check first launch, restart, disabling, re-enabling, repeated changes, missing mods,
  failures and sessions with matching and differing mod sets. Verify both languages,
  keyboard and mouse behavior, saved preferences and the absence of runtime unloading.
