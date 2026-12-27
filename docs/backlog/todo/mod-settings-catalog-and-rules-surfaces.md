# Mod settings and host rules need clear native settings surfaces

- Status: Todo
- Priority: High
- Category: Mod API / settings UI / pixel-art assets
- Source: Owner feedback, 2026-12-27
- Depends on: `mod-configuration-api-and-bepinex-storage.md`; `online-player-and-interaction-surfaces.md`

## Player outcome

From the game's settings, players can find the Mods page, identify a registered Mod, search for it, and open its local settings when it has any. Hosts can find session-wide Mod rules in a separate Rules page. No extra browser, trust or configuration action appears unless it serves the requested task.

## Design

The current design reference is [docs/design/game/ui-and-settings.md](../../design/game/ui-and-settings.md).


- Add a Mods tab to the game's settings page. Show every CUO-discoverable Mod with a pixel-art icon, Mod ID, name and description.
- Expose an icon reference and optional URL through the CUO Mod metadata/manifest. Show an external-link action only when a URL is declared, and open it with the system default browser.
- Add a configuration-detail action only when the Mod registered local settings. Open that Mod's configuration and provide an in-page return action.
- Search by Mod ID and name. Pinyin matching is optional.
- Replace the current Management label and rules-editing role with a Rules surface that lists the available host-owned multiplayer settings. Keep member-management and ban operations on the separate task-owned path established by the related UI ticket.
- Draw original pixel-art icons for every currently maintained first-party Mod, with recognisable silhouettes at the actual list size and a consistent game-appropriate palette. Determine the complete set from the current build and registration catalog rather than a remembered list.
- Localize CUO-owned interface text and preserve each Mod's supplied metadata. The current reusable control set comes from the configuration API ticket, while Mods remain free to register their own setting controls.

## Optional external-link warning

For destinations outside `github.com` and `nexusmods.com`, the UI may warn before leaving the game. If implemented, the dialog shows the warning, full destination URL, a clear open question and a disclaimer. Yes, No, Copy to clipboard and Trust this domain and port each close the dialog. Trust suppresses future warnings for that domain and port while opening the requested URL. Matching must use real domain boundaries, not a textual suffix.

## Acceptance

1. The native settings page opens the Mods tab and displays every registered Mod from the actual catalog, including its metadata and the corresponding pixel-art icon.
2. Search by ID and name finds the expected rows. If pinyin is supported, it is optional and does not freeze the settings screen.
3. The browser action opens the declared URL through the system browser. The configuration action is unavailable without local settings and opens the correct Mod settings with a working return path when they exist.
4. The Rules surface exposes all host-owned multiplayer settings and no unrelated member or ban workflow.
5. If the optional warning is implemented, verify allow, deny, copy, trust, repeated trusted navigation, and domain/port boundary cases. Every dialog action closes the dialog.
6. Inspect the real settings screens at representative scale and verify search, navigation, metadata legibility and icon readability. A control-presence test alone is insufficient.
