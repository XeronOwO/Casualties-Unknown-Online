# Choose which mods load on startup

- Status: Done
- Priority: Medium
- Category: Mod management

## Player outcome

From the Mods tab, players can enable or disable an installed mod and see when the choice
will take effect. The running game and any current session keep their original set of mods.
A disabled mod remains easy to find, identify and turn back on.

## Run sheet

- [x] Separate the installed catalog from the set selected at startup.
- [x] Respect the choice before registration and enforce active peer dependencies.
- [x] Show the choice and restart feedback in the local catalog in both languages.
- [x] Check restart, settings, persistence, controls and peer compatibility.

## Player journey

After installing an add-on the player can use it on first launch. In Settings,
Mods, the player can turn it off and see that it stays active until restart.
Closing settings, changing scenes or joining a host must leave the session
alone. Turning it back on before quitting cancels the pending change. After
restart the same row remains searchable and can be enabled there. A missing
or disabled mod must never require a file edit to restore a remembered choice
once installed. Updates keep the player's explicit decision. Joining a world
continues to use the set that is actually running.

## Design

Extend the local catalog in `docs/design/game/ui-and-settings.md`. Both the main
and pause menus should show the same next-launch choice without changing host rules.

## Startup control

CUO owns the per-id startup switch in its local BepInEx configuration.
Every mod retains its own settings file. Use the validated declaration to
populate the catalog, even when the entry is off. Only the selected entries
can claim namespaces and start. Report only successful starts to peers.
A dependency that is off blocks its dependents without editing their saved
choices. Both the crafting and pinyin shells have standalone patch paths.
With CUO installed these wait for selection. An unrelated BepInEx plugin
is outside the CUO mod lifecycle.

## Catalog

The startup control sits above a row's web and settings buttons. It shows
the requested setting in words. A pending change adds a line explaining
what is running now and when that will change. Toggling back removes the
line. Keep the search text, scroll offset and selected button. A disabled
row reads its icon, links and optional translations directly from metadata.
The framework has no switch. See [the loading contract](../../en/reference/mod-api.md#how-a-mod-is-loaded).

## First checks

A failing Bind used to leave the rejected entry in the handshake list. The
regression failed before the change. The handshake now describes exactly the
entries whose Start succeeded. Local tests also load three successive clients
from one configuration, check undo and a dependency chain, and check namespace
ownership after uninstall and reinstall.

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

## Verification

The switch is available in the native settings catalog for all five installed
add-ons. CUO remains available. The selected value persists across restarts,
without unloading running code. No edit to the base release layout was needed.

On 2026-12-28 both owned IP Direct clients loaded `d2ff4ddd0` after the
Pinyin acceptance deployment matched all 62 files. The checks ran at
1280 by 770 with in-process pointer clicks and submit events.

- `settings-page` passed in 15.7 s. Checked both languages, icon and site
  actions, wrapping, search, navigation and the existing local editor.
- `mod-startup` passed in 110.1 s. A filtered keyboard selection survived
  the change, undo removed the notice, and pointer input switched off
  Pinyin Search and Recursive Crafting. Both patch owners were still active.
  After a normal host restart both were absent. The guest retained both.
  Chinese name search found the inactive pinyin row with its icon and link,
  without a settings button. Switching on in English showed the restart
  notice. Both peers joined with different local mods. A second normal host
  restart restored both patches and the pair joined again. All 25 protected
  configuration files matched their initial bytes and write times afterwards.
- Both cases reported zero errors. The startup check counted two host and
  eighteen guest warnings. The logs included sample content diagnostics,
  item projection, a layer draw discrepancy and discarded old-epoch packets
  across the world changes. No startup failure was reported.
- Release built cleanly. All 8,533 functional and 950 repository tests
  passed, as did format. Tests cover missing shared mods, version and
  fingerprint differences, failed startup, absent dependencies, cycles,
  reinstall and namespace reuse. The live pair differed in local mods only.
  No external BepInEx-only plugin, Steam join or physical input was tested.

Repeat with the two named cases on a fresh owned Direct pair. The launcher
checks the process and endpoint before each normal host close. The original
configuration backup spans both replacements.
