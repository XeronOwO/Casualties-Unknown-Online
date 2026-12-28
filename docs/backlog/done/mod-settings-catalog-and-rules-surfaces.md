# Mod settings and host rules need clear native settings surfaces

- Status: Done
- Priority: High
- Category: Mod API / settings UI / pixel-art assets
- Source: Owner feedback, 2026-12-27
- Depends on: `mod-configuration-api-and-bepinex-storage.md`; `online-player-and-interaction-surfaces.md`

## Player outcome

From the game's settings, players can find the Mods page, identify a registered Mod, search for it, and open its local settings when it has any. Hosts can find session-wide Mod rules in a separate Rules page. No extra browser, trust or configuration action appears unless it serves the requested task.

## Run sheet

- [x] Trace the native settings entry points, catalog, metadata and current rule controls.
- [x] Register icons and links, implement search, local details, return and safe link handling.
- [x] Separate host rules from the roster and local controls. Align both languages and the API examples.
- [x] Verify the game menus, input, layout, host and member behavior, then review the original scope.
- [x] Make the website action recognizable as an external destination and check it in the running menu.

## Website action

A player comparing two actions on the same row should be able to tell
which one leaves the game before hovering. Draw a small open window with
a stepped arrow leaving its upper right corner. Keep the right-facing
chevron for local settings. The outer button border remains the hit area.
Check the artwork on rows with both buttons and on rows with only a
website. Preserve the hover description, destination and confirmation
behavior. The decoration must not intercept input.

## Interaction checks

A player opens Settings from the main menu or while playing and chooses
Mods. The name and icon identify a mod first. Its id and description help
distinguish similar entries. The player can search by either name or id,
open a local editor, make a change and return to the same filtered list
and scroll position. A mod with no settings still appears. It cannot open
an empty editor. Clearing an unmatched search brings the list back.

Search input belongs to the field. Changing tabs, returning, closing and
reopening must leave the game and the underlying menu usable. Clicking an
external link must never open the editor underneath it. An unfamiliar
destination must be readable in full before any browser launch. Trust is
local and specific to the destination host and effective port.

A host opens Rules to change a shared option. Other players see the current
value without an editable control. Personal choices stay on each client.
Member actions and bans stay on Players. Verify both languages and a long
mod title at the actual menu size. Check the first and final visible rows,
scroll bounds, focus, the no-results state and repeated entry.

## Art direction

Compare silhouettes and contrast at the same on-screen scale as the game's
equipment before approving the icons. In the installed build, handheld
electronics use very small, irregular grey housings, fine cables, restrained
highlights and small lit displays. Tools use separate worn metal and grip
tones. Character art ranges from small, dark sprites to much more detailed
portraits. The inventory scale fits this list. A bright cartoon treatment
with faces, decorative glints and uniform outlines did not match it. Draw
new equipment motifs from scratch. Keep game assets and study sheets local.

## Implementation and review

The first local menu check on `054fdbc6f` showed six entries and all
six original icons. Both local editors opened. Returning from a scrolled
list restored the same offset. A same-frame retry of the link dialog
failed after cancelling because Unity had not released the previous
CanvasGroup. Reuse the menu group and restore its prior state on close.
Also remove the duplicate editor heading and let mods supply localized
names and descriptions while keeping their declared names searchable.

The optional phonetic search is outside this pass. Substring matching
covers IDs, display names and translated names without loading a search
plugin. A recorded link sink checks the actual dialog callbacks without
opening a system browser or writing to the player's clipboard.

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

## Verification

**Pass** on `744aaa19662c421329559f19ee8844849d99cb28`, Pinyin edition
with Acceptance. The deployment verifier matched 62 files. Both Direct IP
clients verified 376 patch targets. The Release solution built without
warnings, all 8,488 functional tests and 949 normative checks passed,
and the solution format check passed.

- In the main menu at 1280 × 770, the native settings panel kept its five
  stock tabs and gained a sixth. All six entries (CUO plus five mods) had
  distinct 24 × 24 icons, IDs, descriptions and website actions. Only CUO
  and Pinyin Search offered local editors. The last row was readable at
  the bottom. Returning from an editor preserved the scrolled position
  (132.38 canvas units). Original and localized name searches both found
  Pinyin Search. Switching to the first tab restored native controls,
  including reset. Closing and reopening created one catalog.
- In `settings-page` (16.6 s), the host opened the in-game settings,
  checked both languages, an empty search, clearing, name and ID filtering,
  a long title and plain-text description, and the fallback icon. A mod
  without settings had no editor. Opening the Pinyin editor, turning it
  on, resetting the native options and reopening the editor left both the
  checkbox and the standalone configuration on. Restoring the initial
  off value left the member's on value intact.
- The prompt displayed the full address, warning, scope of trust and four
  actions. The actual buttons dismissed the prompt, including same-frame
  reuse. Cancel issued no request. Copy issued a single copy. Open once
  and trust-and-open each issued one navigation. The next URL on the
  trusted host and port and an allowed HTTPS destination went directly
  to the browser sink. Tests cover lookalikes, alternate ports and
  unsupported schemes. The last browser and clipboard calls were recorded
  in-process. No external application was started or clipboard overwritten.
- In `mod-join-rule` (21.8 s), the host changed the rule across all three
  choices in English and Chinese. The member saw the matching value with
  no picker in each case. Players still owns the roster and bans. The
  session setup took 35.3 s. Neither client logged warnings or errors
  during the two cases. All 25 protected files matched their original
  names, contents and modification times after exit.
- To repeat, deploy the Pinyin edition with Acceptance, verify the install,
  then run the owned `settings-page,mod-join-rule` suite. For the main
  menu use a separate owned host and the `native-mod-settings` recipe
  with `open`, `mods`, `bottom`, `edit-cuo.pinyinsearch`, `back`, `stock` and
  `close`. Inspect both ends of the list. The check targets Direct IP and
  the tested viewport. It does not establish Steam behavior or every
  resolution.

## External link follow-up, 2026-12-28

The website glyph now shows an arrow leaving the open corner of a small
window. Its white square strokes are decorative and ignore raycasts. The
settings chevron, outer button bounds, hover text and callbacks are unchanged.

The verified Pinyin Acceptance build
`0.1.0+d021d655040b761d95bdcee6345dcbdc49d7beda` matched all 62 files.
The 701 focused tests and the format check passed. In the native main
menu at 1280 by 770, the catalog reported six entries with website links
and two editors. The captured frame showed a separate arrow and open
frame on both types of row, with space between the glyph and button
border. The adjacent chevron remained a separate action. The preview
row opened a warning without opening an editor. Cancel and all four
recorded routes passed without invoking the external application.

Repeat on an owned host with the `native-mod-settings` recipe. Open the
menu, select Mods, inspect both types of row, then exercise the preview,
prompt, cancel and routes actions. Open the local editor and return.
After selecting the stock tab, wait for the Mods page to become inactive
and Reset to return. The click initially reported the prior page. The
next observation confirmed the native controls and the menu closed.
This verifies the tested scale and interaction paths. It does not measure
how quickly a first-time user recognizes the symbol.
