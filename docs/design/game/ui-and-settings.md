# The game's UI and settings (1.0)

Cited from the 1.0 decompile (`reversing/release-1.0/Assembly-CSharp/`).

## Configuration ownership

CUO and its mods store local preferences and host defaults in BepInEx
`.cfg` files. The game owns its existing options and their saved values.
For example, the game chooses the [recipe list](../mechanics/crafting.md)
palette. CUO follows that choice when ingredients change. Game progress,
such as the deepest layer reached or an unlocked character, remains game state.

## Run settings

A run's settings are a dictionary of named values, seeded from a preset:

- `WorldGeneration.runSettings` is a static dictionary; when it is null the game seeds it from
  `RunSettings.GetPreset("normal").presetValues` (`WorldGeneration.cs:112-114`).
- Every rule reads it through typed getters: `GetRunSettingFloat(name)` (`:136-138`) and `GetRunSettingBool(name)`
  (`:142-144`). A missing key throws, so the preset is the schema.
- The settings UI is built from `RunSettingDisplay`, `RunSettingFloat`, `RunSettingBool`, `RunSettingDropdown` objects
  (`RunSetting*.cs`), and a `RunSettingsPreset` holds the per-preset values (`RunSettings.cs`, `RunSettingsPreset.cs`).
- The run settings the map has cited so far: `baselootdensity` and `basetrapdensity` (`WorldGeneration.cs:64`, `:74`),
  `lootmultiplier`/`trapincrease` (the per-layer accumulation, `worldgen-and-layers.md`), `infectionspeed`
  (`Body.cs:3130`), `timebetweenearthquakes` (`WorldGeneration.cs:1003`), `lockpickprecision` (`Openable.cs:30`),
  `nosleeprestrictions` (`Body.cs:39`).

### Native challenges

The host selects the six switches in the game's challenge section (`RunSettings.cs:206-214`).
A new character gets the native permanent addiction and dose, mind wipe, zero skills, blindness
or peg limbs selected for the run, even when first joining below the opening layer
(`WorldGeneration.cs:258-302`). On return, the character's current skills, eyes, limbs and medication
take precedence. A revive uses the same character and respects the host's skill and inventory rules.

Each player has one local pursuer when the immortal snail is enabled. The native Observer
(`Observer.cs:39-108`) judges pursuit, distance, vision, sound and contact on the target's own client.
The host records the resulting injuries through the usual player reports. Visible positions travel
with each player's movement. On other screens the pursuer is a sprite at 25 percent of the local opacity
behind the local threat. It cannot interact or trigger effects. Hidden, stale and departed targets leave no marker.
See [native challenges](../../backlog/done/native-challenges.md).

### Extra challenges in CUO (1.1.0)

The [difficulty decision](../../backlog/done/retail-difficulty-options.md) makes changes that ease
gameplay individually reversible. Checking a box adds the named challenge. Leaving it unchecked uses
retail behavior. Only Desolate checks all seven. Unchipped and Endless each override three of the
52 stock settings in Tough (`normal`, `RunSettings.cs:222-395` in build 27388784). Applying a preset
starts with `normal` before applying overrides (`PreRunScript.cs:259-280`). A manual edit selects Custom;
the game's own label and tooltip describe the effect (`RunSettingDisplay.cs:38-65`). A world stores
the host's resolved choices, not a preset name. The host draws layer effects; each player uses the
same rules for their own warnings and injuries, including after Continue or a late join.

Hovering over Desolate adds a bright red line after the description supplied by the game.
The line identifies the seven challenges from earlier versions and points to the last section
of Custom settings. This position stays meaningful when the CUO language differs from the
language of the section title. The tooltip uses the first native hit and its stable description
key, never the text or the name of the language pack. Only the added line follows the live CUO
language. The cached display string is separate from the game's description and the preset
values. See the [menu check](../../backlog/done/desolate-preset-tooltip.md).

## The game's windows

- `PlayerCamera` owns the game's panels: `craftingPanel` (the craft window), `WoundView` (the limb window), the
  container/backpack panel, and the trade window. Each is an `SetActive` GameObject toggled by a key bind or an
  interaction; the windows' own components hold the layout.
- The settings menu (`SettingsMenu.cs`) is the game's own options window; it plays the UI click through
  `PlayUISound("miniClick", 1f)` (`SettingsMenu.cs:192`), while adaptive buttons play `"click"`
  (`AdaptiveButton.cs:51/61/65`).
- The language is a runtime choice (`Language.cs`, `LanguageSelect.cs`, `Locale.cs`); the text catalogue is loaded per
  language at startup, and a missing language logs the game's own "Language missing!" line.

## Mod configuration and rules

The game retains its native preferences and their defaults. CUO and each mod
own separate BepInEx configuration files. A standalone plugin may share its
existing file with its CUO editor. The [configuration API](../../en/reference/mod-api-services.md#mod-configuration)
keeps local values on the player's machine. Hosts send complete rule snapshots
after joins and changes. Members display the announced values without changing
their own hosting defaults. Acceptance protects the installed files outside
the mod lifecycle.

Open **Settings → Mods** in the main or pause menu to find an installed mod
by name or id. Its description, optional embedded PNG and optional web page
come from its local declaration. CUO uses short, original equipment studies
at 24 × 24 pixels, with cool highlights on casings and small lit displays.
Compare new icons in the scrolling list and against the native inventory
at play size. A genre label alone does not establish a visual match.

The local switch on each add-on chooses whether it loads next time. CUO stays
available to manage the list. New ids start enabled. The loader saves that
choice under **Mod startup** in its BepInEx file. Each add-on still owns its
settings. Show any restart reminder or dependency problem next to the id.
Undo clears the reminder. The current run and the peer handshake use only
the mods that started successfully. A disabled row keeps its declared name,
translations, icon and link. It cannot open a live editor.

A local editor opens beside the catalog in the same tab. Returning restores
the query and scroll position. A mod without a local setting has no editor.
The original reset button applies to game options only. A web link opens in
the system browser. A prompt for an unfamiliar host displays the full address.
Copy, cancel, open once and trust-and-open each dismiss it. The local trust
list is scoped to the host and effective port.

**Online → Rules** holds shared rules and templates. Only the host can
change them. Player actions and bans belong to **Players**. **Online → Mods**
appears for temporary layout controls. It does not duplicate local editors.

## Measurement units

`Units.cs` holds the game's unit conversions (temperature, distance, volume); a panel that shows a number uses these
converters, so a mod that prints a number should use the same units as the game's own label.

## Key binds

`Settings.cs` binds every action to a `KeyCode`; the map has cited `attack` = 323 (Mouse0, `Settings.cs:388` area),
`iteminteract` = 324 (Mouse1, `:396`), `craft` = 99 (C, `:436`). `KeyBinds.GetBind(name)` resolves a name to its current
code, and the player can rebind it, so a patch that reads input must ask the bind, never a literal code.

CUO appends its actions and each mod's registered actions to the Input list returned to
`SettingsMenu`. The game renders a normal `SettingKeybind` and runs its own key capture.
Its backing settings list stays unchanged. Apply and reset write to the owning BepInEx
file. Sample each binding before mod updates, suppress text entry and capture, and
require a fresh press after focus returns. For room voice the microphone follows this
hold only while the session is active. Listeners change their own mix on Players.

## What the mod must respect

- A CUO surface that shows a number uses the game's own unit conversion and the game's own label wording.
- The game's own window is reused for player-facing features when one exists; a parallel CUO window needs a recorded
  blocker and the user's direction.
- A run setting that a mod's rule depends on is read through the game's getter, never a copied constant.

## Not covered here

- The layout geometry of the game's windows (rects, anchors): not mapped yet; `docs/design/surfaces/` covers the mod's
  own surfaces.
- The full key-bind table and the settings menu's page structure.
