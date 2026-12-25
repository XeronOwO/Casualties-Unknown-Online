# The Online UI's art and controls are placeholders

- Status: Done on 2026-10-15. All three failures from October 14 passed after the fix.
- The October 1 review had left the palette judgment open and the control layout unverified.

- Priority: High
- Category: Online UI / presentation and interaction
- Scope (2026-09-26): Use the native game's art as the reference throughout the Online UI.
  Replace the row of buttons masquerading as a dropdown with a proper dropdown control.
  Let players choose arbitrary colours with a palette or RGB entry instead of restricting them to presets.
- Related: `done/online-ui-panels-request-alpha-blend-false.md` (the theme's blended frames), `done/cuo-launcher-button-obscures-the-view.md` (the launcher's idle fade), `docs/evidence/selfchecks/ui/online-ui-window-selfcheck.md`, `docs/evidence/selfchecks/ui/online-ui-polish-selfcheck.md`

## The gap

Three asks, one family: the Online UI is hand-rolled IMGUI in a theme of its own, and it ignores the game's own visual language.

1. **Art.** `OnlineUiTheme` is a flat dark panel with a 1 px border, a system font and a palette chosen
   when the window was built. It does not read as this game, whose own screens use its sprites, fonts
   and panel shapes.
2. **Controls.** There is no dropdown: a "choice" is a `GUILayout.Button` showing the current value
   which, when clicked, lists the options as more buttons (the shape the user described). The same
   hand-rolled shape is used wherever a small choice set exists.
3. **Colour.** The player colour is a fixed preset row, so a player cannot pick an arbitrary colour.

## What done looks like

- The Online UI's surfaces read as part of the game — its panel shapes, palette, typography and control
  look — reusing the game's own UI assets wherever a mod can reach them.
- Choice controls behave like real controls: a dropdown that opens, tracks the pointer, closes on
  click-away, Escape and selection; a colour input that accepts any colour the player wants.
- No regression: the existing actions, hotkeys, layout anchors, translation keys, the launcher's idle
  fade and the blended frames keep working, and the gates that pin them stay green.

## Decision (2026-09-26, user ruling)

- **Destination: rebuild the Online UI on uGUI, reusing the game's own controls and art — staged.** The
  game is uGUI + TextMeshPro with zero IMGUI, so "reads as the game" is not reachable from the IMGUI
  shell: `GUIStyle.font` cannot take a `TMP_FontAsset`, every control would stay hand-rolled, and an
  IMGUI window is invisible to the game's `EventSystem` — the reason `OnlineMenuInputGuard` exists.
- **Colour input: a hex field plus a swatch grid.** The game has no colour picker and no player-colour
  feature at all (every `SetColor` site is a crystal or an effect; no `ColorPicker`/HSV class in the
  assembly), so rule 8's "reuse the native UI" cannot be satisfied on this surface — this is the recorded
  blocker, and the chosen form follows the game's own hex idiom
  (`ConsoleSettings.hexBackgroundColor/hexTextColor` parsed by `ColorUtility.TryParseHtmlString`,
  `ConsoleScript.cs:1635-1643`). A swatch grid sits beside it for speed.
- **Scope call (technical, recorded rather than asked):** the non-goal below means the game save and the
  session, not a local UI preference. An arbitrary colour is not an index, so the colour needs a new
  local config entry, and that entry rides the Preferences profiles like every other preference key; the
  wire is untouched because `NetColorRgbaMsg` already carries four floats.
- **The pins are a design input, not cleanup:** the stage that moves a pinned surface re-pins it in the
  same change (the launcher's rect and idle-fade contract, the theme's draw census, the blended-frame
  census), and the pin set stays green throughout.

## Reconnaissance (2026-09-26)

The fact base the overhaul is built on:

- **The "dropdown" is confirmed**: `OnlineUiPreferencesDrawer.DrawDropdown` renders a `GUILayout.Button`
  showing the current value and, when open, one more button per option **inline in the page's flow** — no
  overlay, no click-away dismissal, no keyboard, no max height, no own scroll. Three call sites (log
  level, language, player colour) and three independent open/closed booleans on `OnlineUiWindowState`.
- **The colour limit is local only**: the picker offers eight `ColorKeys` and the config stores an `int`
  index, while the wire already carries four floats (`NetColorRgbaMsg` on the handshake, join and colour
  messages; `MemberPresenceTable.SelectedColor`; `OnlineUiContext.PlayerColor`).
- **The game uses uGUI + TextMeshPro and zero IMGUI** (no `OnGUI`, `GUIStyle`, `GUILayout` or `GUI.*` in
  the whole decompiled assembly). It has a real dropdown (`TMP_Dropdown`, `SettingsMenu.cs:105-116`,
  `RunSettingDisplay.cs:108-113`) plus Slider, Toggle and `TMP_InputField`, built from `Resources.Load`
  prefabs (`Utils.cs:10-19`: `Special/SettingsMenu`,
  `Special/GameSettingFloat|Int|Dropdown|Bool|Input|Language`). Interactions play
  `PlayerCamera.PlayUISound("miniClick"/"click")`, and there is a global `PlayerCamera.uiScale` the mod
  never consults — the mod has no UI sound, no scale and no tooltip outside its console.
- **The look is prefab-serialised**: fonts are TMP assets and `Image.type`/9-slice never appears in code,
  so neither can be read from the decompiled tree — they need a runtime probe or come free by
  instantiating the game's own prefabs.
- **Reuse is mechanically cheap**: `UnityEngine.UI.dll` and `UnityEngine.IMGUIModule.dll` ship in the
  game's `Managed` (and `UnityEngine.UI.dll` is already vendored in `references/`); the game-assembly
  binding gate forbids only `Assembly-CSharp`. Canvas anchors exist (`PreRunScript.instance.mainCanvas`,
  `PlayerCamera.main.mainCanvas`).
- **Our own pins are the hardest constraint**: `OnlineUiLauncherFadeTests` pins the theme and the
  launcher as source text with explicit ceilings (six `GUI.DrawTexture(` calls in the theme, five in the
  frame, a five-row surface census, the launcher's verbatim rect); `OnlineUiOverlay.cs` sits at 576 lines
  against the 600-line aggregate gate. `ui/online-ui-selfcheck.md` is historical — do not cite it.

## Stages

Each stage is a cycle of its own: red where behaviour changes → implement → gates → independent adversarial review → one commit.

1. **S1 — facts and host.** A read-only runtime probe for the four unknowns (the active `TMP_FontAsset`,
   a live settings row's `Image.sprite` / `Image.type` / `pixelsPerUnitMultiplier`, the chrome colours,
   `PlayerCamera.uiScale`) plus a uGUI host that parents a canvas under
   `PreRunScript.instance.mainCanvas` / `PlayerCamera.main.mainCanvas` and instantiates
   `Special/GameSettingDropdown` and `Special/GameSettingInput`. Verifiable here: the pure parts by test,
   the rest by build and the gate set; the logged values come from one game run.
2. **S2a — the native surface and the launcher (landed 2026-09-26).** CUO's canvas parented under the
   game's canvas, ACTIVE and interactive, with the launcher button on the game's own control prefab and
   the idle fade applied to that control. The launcher is the slice that proves the whole mechanism —
   canvas lifecycle, a game prefab instantiated for real, uGUI input, hover, the game's own click sound,
   the intent channel — before six pages ride on it, and it is small enough for one game run to judge.
3. **S2b — the window family on the surface (landed 2026-09-26).** The window shell, tabs and page controls on the game's own
   control prefabs, drawing on the surface S2a proved. The IMGUI theme then stays only for the surfaces
   not yet migrated.
4. **S3 — free colour (landed 2026-09-26).** The hex field and swatch grid on the uGUI controls, the config entry and its
   profile carry, the free-colour path through `PlayerColorValue`/`PlayerColorResolver`, and a live
   swatch. The wire is untouched.
5. **S4 — retirement pass (landed 2026-09-26).** The blocking the migration made redundant — or harmful —
   is retired: CUO's own guard leaves CUO's own surface alone (a blocker laid over it covered the launcher
   and the window and swallowed every click on them), and both world input paths now ask ONE pointer
   census, which knows the launcher's rectangle. The IMGUI faces were then decided one by one: the command
   console overlay STAYS IMGUI (a developer surface with a text input, and the reason the modal blocker
   survives), while the quick panel and the player context menu move in S5 and the world-space overlays in
   S6.
6. **S5 — the last player-facing IMGUI panels (landed 2026-09-26).** The quick panel and the in-world player context menu onto
   the game's own controls, on the surface S2a/S2b proved. They are the last consumers of
   `SetOnlineUiScopedBlocks` / `OnlineUiBlockRect` / `OnlineScopedRaycastFilter`, so that mechanism retires
   with them (the same round, not a later one).
7. **S6 — the world-space overlays (landed 2026-09-26).** The nameplates, the off-screen arrows, the network HUD and the
   location pings onto TMP labels on CUO's canvas, so their typography comes from the game's own font asset
   rather than from the IMGUI skin's built-in font. They take no input, which is why they were the last
   face left: what is left to win there is the look, and no control is involved.

## What landed — S1 (2026-09-26)

The stage's premise was that the four unknowns need a runtime reading and that the host which can take one is adapter-side, because only the adapter may reach the game's canvas. Both landed; the reading itself needs one game run (self-check: `docs/evidence/selfchecks/ui/online-ui-native-facts-selfcheck.md`).

- **The probe.** `IOnlineUiNativeFactsQuery.Capture()` (Runtime port, adapter implementation) builds a
  CUO canvas under the game's own main canvas, instantiates `Special/GameSettingDropdown` and
  `Special/GameSettingInput` into it, reads the game's font asset, a row's `Image` sprite / type /
  pixels-per-unit multiplier / 9-slice border, a bounded census of the live canvas' image styles and
  `PlayerCamera.uiScale`, and disposes the probe the moment a reading is complete — or, at the latest,
  when the adapter is disposed; between attempts the inactive canvas and its rows stay in place, because
  two of the four facts appear at different moments and rebuilding them per retry would be waste. The
  hierarchy is inactive from its first statement, so nothing renders, takes input or joins the game's
  `EventSystem`.
- **The pure half.** The Runtime owns when to stop asking (`OnlineUiNativeFactsCapturePolicy`: 500 ms
  between attempts, a five-minute deadline, an attempt budget, four terminal states) and how a reading
  reads (`OnlineUiNativeFactsReport`, `OnlineUiNativeStyleCensus`) — 29 facts across four classes that
  need no game.
- **The boundary held.** Unity objects stay adapter-side: the port carries plain values
  (`OnlineUiNativeFacts`), the plugin resolves it optionally and prints the report once, and the plugin
  project still binds no game assembly. The adapter's port census is 13 ports / 17 members.
- **Deliberately not spawned: `Special/SettingsMenu`.** Its `Start` builds the whole settings screen and
  claims the static `SettingsMenu.instance` that the game's own `OpenMenu` returns early on, and its
  `Close`/`ResetToDefault` write the settings file (`SettingsMenu.cs`), so only the row prefabs are a
  safe probe target. The rule is pinned with a mutation control that adds exactly that load.
- **The reading is pending, by design.** Nothing was deployed this cycle, so the four values come from
  the first game run with the built plugin: the probe logs them once under the `CUO UI native facts`
  prefix, and logs a single warning naming what stayed missing if the deadline passes. S2 must not
  depend on the values before they land — it can be built against the host and the reading's shape,
  which is what this stage fixes.

## What landed — S2a (2026-09-26)

The mechanism first, the window second: S2a makes the game's own UI a surface CUO stands on, and proves it
with the one control that is small enough to be judged on its own. Self-check:
`docs/evidence/selfchecks/ui/online-ui-native-surface-selfcheck.md`.

- **The live surface.** `OnlineUiSurfaceHost` (GameAdapter) creates CUO's canvas as a CHILD of the game's
  own canvas — active, sorting 30000, with a `GraphicRaycaster`, the in-run canvas preferred over the
  pre-run one, rebuilt when the canvas it hung on is destroyed or deactivated, and an EventSystem created
  only when the scene has none so the game's input stack is never duplicated. A frame that arrives before
  the game has a canvas is dropped; the surface never throws at the frame callback and owns nothing that
  outlives the adapter.
- **The launcher is the game's control.** `OnlineUiLauncherView` instantiates
  `Special/GameSettingLanguage` — the same button-row prefab the game's settings screen uses for a
  language row — and stretches it into the launcher's rect (right margin 12, top margin 12, 158 by 34,
  top-right anchor): its sprite, 9-slice, font and scale come with the prefab instead of being guessed, and
  the caption comes from the Runtime's own rule. The idle fade's alpha lands on the control's
  `CanvasGroup`, so both halves fade together, and the pointer fact is POLLED from the rect (uGUI's
  enter/exit callbacks fire on movement, so a launcher appearing under a stationary pointer would never
  report the hover that keeps it opaque). A click queues the intent BEFORE the game's own `miniClick`
  plays. If the game ever moves the prefab, a plain uGUI button keeps the window reachable and a warning
  names the miss.
- **The Runtime half.** `OnlineUiFrame` (caption + opacity), `OnlineUiIntent`/`OnlineUiIntentKind` (the
  click, the hover flips), `OnlineUiLauncherText` (the `▲`/`▼` marker rule) and the port
  `IOnlineUiSurface` (`Tick` / `Push` / `TryDequeueIntent`) — plain values, no Unity object crossing the seam, the
  14th port and the 19th member of the adapter composition.
- **The plugin's half.** `OnlineUiHost` drains the intents (the click calls the overlay's
  `ToggleWindow`, which keeps the Home → Players landing while a session runs) and pushes one frame per
  update, the rule asked with the runtime clock and the caption rebuilt only when its inputs change. The
  IMGUI launcher, its theme style and its alpha overload are deleted; the theme now draws only the
  surfaces that have not migrated (the modal window's frame, the quick panel, the context menu, the
  console overlay), and a pin scans the plugin for the IMGUI launcher's own fingerprints growing back.
- **Startup follow-up (live visual check, 2026-12-19).** The owner-reported A/B remains important: the launcher appeared with HotRepl loaded, disappeared when its entry DLL was removed, and removing Pinyin alone did not restore it. `HotRepl/src/HotRepl.BepInEx/ReplPlugin.cs` sets `gameObject.hideFlags = HideFlags.HideAndDontSave` in `Awake`; BepInEx 5.4.23.4 attaches plugin components to one shared manager object. CUO now owns its Unity callbacks on a separate persistent object. For build `0.1.0+8bec8044e9c7817ef9aad9781f4426f0fa566073`, the complete 31-file HotRepl directory was temporarily moved outside the active plugin scan; all file hashes matched before and after. The pre-deployment CUO backup also had no PinyinSearch assemblies. One retail game instance showed the CUO Online launcher at top-right on both the startup warning and title-art screens with neither HotRepl nor PinyinSearch in the active plugin tree. No world was loaded and no lobby or multiplayer action was taken. `latest.log` records CUO startup complete with `lifecycleFailures=0` at 00:57:41.600 and `Online UI surface created under Canvas` at 00:57:42.998; the run had zero errors and one unrelated CuoExample liquid warning. After exit, HotRepl was restored with all 31 hashes preserved. This confirms visual presence without HotRepl or PinyinSearch; launcher interaction and multiplayer remain untested. Full Standard and Pinyin packages for this build were verified and contain no HotRepl files.

### Limits recorded with S2a

- **The "no second launcher" pin is a fingerprint scan, not a proof of absence.** It looks for the theme's
  launcher style, the alpha overload the launcher used, and the launcher's GUI-space rect over the plugin
  tree; a launcher regrown at ANOTHER rect, or drawn through a different call, would slip past it — the
  rect literal is what catches the ordinary regression.
- **The surface rebuilds whenever the game's canvas is deactivated**, costing one canvas destroy and one
  instantiation of the game's prefab on the next frame; it recovers, and the churn is unmeasured (a game
  run shows whether it happens in practice).
- **The launcher's rect is on no input-blocking census** (`IsPointerOverUi` and the scoped blocks cover the
  IMGUI surfaces only), so a middle-click over the launcher still pings: pre-existing launcher behaviour,
  and the surface's input-blocking story belongs to the S4 retirement pass. **(Closed by S4: the launcher's
  polled rectangle is a fact of the pointer census both world input paths ask, and the guard no longer
  covers CUO's own canvas at all.)**
- **The EventSystem rule pins "no ENABLED one"** — which is what `EventSystem.current` reports; the game
  dereferences it unguarded from its pointer-over-UI path, so the distinction is expected to be
  unobservable in practice.

## What landed — S2b (2026-09-26)

The window that S2a made reachable stopped being an IMGUI panel of its own. It is now a display list the
game's own settings rows render, driven through the same surface, the same frames and the same intent
channel the launcher proved. Self-check:
`docs/evidence/selfchecks/ui/online-ui-window-family-selfcheck.md`.

- **The model (Runtime, pure).** `OnlineUiElementKind` (label, button, text field, toggle, dropdown,
  slider), `OnlineUiTextStyle`, `OnlineUiElementModel` (one flat record, a factory per kind),
  `OnlineUiRowModel`, `OnlineUiWindowModel` and `OnlineUiControlIds`; `OnlineUiFrame` carries the window
  (null = closed), `OnlineUiIntent` carries the control id and the payload, and
  `OnlineUiRowLayout.LineOf` is the pure wrap rule — whether a member's twelve buttons form two lines or
  three is decided, and tested, without a Unity runtime.
- **The controls are the game's.** The adapter instantiates the settings screen's own rows:
  `Special/GameSettingLanguage` for every button and the tab row, `GameSettingBool` for a checkbox,
  `GameSettingDropdown` for the three choices, `GameSettingFloat` for a slider (child 2 shows the value),
  `GameSettingInt`'s `TMP_InputField` for a text field. The window's frame reuses that prefab's sprite,
  `Image.type` and pixels-per-unit multiplier, and every label takes the game's font and size from it — so
  the only thing CUO still chooses is the tint.
- **The shell.** `OnlineUiWindowView` owns the frame, the draggable title bar, the close control, the tab
  row and the scrolling page, and reconciles one model per frame: a control is reused when its kind and id
  still match, written only where it changed, and destroyed when the model drops it. The frame is a raycast
  target, so a click inside the window can no longer reach the world behind it, and the window's own rect
  is polled into the fact that keeps an in-world right-click out of the world menu.
- **The plugin builds, it does not draw.** `OnlineUiPageBuilder` is what a page writes to; every control
  registers the action its id carries, so the model goes out as a value and the intent comes back to the
  same registration (an id the current model no longer offers is dropped and logged). `OnlineUiWindow`
  keeps the tab row and the `switch (_state.Page)` dispatch; the six drawers became `Build(ctx, page)`.
- **The user's three asks, where S2b touches them.** The "dropdown" that listed buttons inline is gone:
  log level, language, player colour and the native-binding parity level are the game's own
  `TMP_Dropdown`, which opens, tracks the pointer and closes on click-away, Escape and selection. The
  hand-rolled toolbar and the `Toggle`-as-button shape are gone with it. (The free colour input is S3.)
- **Deleted in the same round.** The IMGUI window and its `GUI.Window`, the theme's window/title/label
  styles, `OnlineUiWindowState.Scroll` and the three dropdown booleans, and the overlay's 21-parameter
  draw call (it now takes the frame's context). The theme now draws only the quick panel, the context menu
  and the console overlay.
- **The controls carry the prefabs' own size.** The adapter seeds each view's `LayoutElement` with the
  game's row prefab `sizeDelta`, because the game places those rows by hand and a layout group reads
  nothing off a rect — without that seed a row whose prefab carries no layout value would lay out at zero
  height. A model width hint still wins over the seed.
- **The pins moved with it, in the same change.** `OnlineUiLauncherFadeTests`' theme census lost the
  window's row; `OnlineUiConsolePageRemovalPinTests` re-anchored the tab row and the page dispatch onto the
  model build (same contract: six tabs, `tab.<page>` keys read from source, one case per page);
  `OnlineUiSurfacePinTests` pins the new frame shape and gained a "pushes no window" mutation;
  `OnlineUiWindowSurfacePinTests` is new (14 pins + 16 real-source mutation rows) and
  `OnlineUiRowLayoutTests` covers the wrap rule including the line spacing. No port was added (14 ports /
  19 members).

### Limits recorded with S2b

- **The look, the layout and the input are the user's run.** No test can instantiate a `GameObject`, so
  whether the game's row prefabs behave when instantiated ACTIVE, whether the layout reproduces the IMGUI
  window's shape, whether the wheel/typing/click reach the controls, and whether the result reads as this
  game are all game-run observations. The S1 reading that could align the chrome colours is still pending.
- **The window depends on the native surface.** A composition without an adapter has no canvas and
  therefore no window — the trade S2a already made for the launcher, and the reason S4 owns the remaining
  IMGUI surfaces.
- **The pointer-over-window fact is one frame old** (it is polled and reported as a flip), so a world
  right-click in the frame the window appears or disappears is judged against the previous frame.
- **The free-text field borrows the integer row's prefab** — the only input field a mod can reach — and
  sets its content type and character limit on the instance.
- **Layout hints are hints, and the sizes are seeded.** A width that does not match what a prefab actually
  prefers shows up as a row wider or narrower than intended; the prefab's own `sizeDelta` is seeded into
  each control's layout so nothing collapses, but whether the authored size reads well here is a run
  observation.

## What landed — S3 (2026-09-26)

The player colour stopped being a choice among eight presets. A colour the player names is not an index,
so the preference now carries the colour itself and the picker is a hex field plus a palette of blocks;
the surface S2a/S2b proved carries both. Self-check:
`docs/evidence/selfchecks/ui/online-ui-free-color-selfcheck.md`.

- **The codec is the Runtime's, and it is pure.** `PlayerColorValue.TryParseHex` / `ToHexString` read and
  write the game's own hex idiom in exactly two forms (`#RRGGBB`, `#RRGGBBAA`; either case, surrounding
  space ignored) and refuse everything else — including the three-digit shorthand, so a value that is
  still being typed never parses. That is what lets the rule be tested without Unity, and what lets the
  page tell a valid colour from a half-typed one.
- **The preference is the colour.** `[UI] PlayerColor` replaces `[UI] PlayerColorIndex`: empty = the
  automatic per-SteamId palette, otherwise the colour's own text. `PlayerColorConfigEditor` reads and
  writes it as a `PlayerColorValue?`, a selection that changes nothing writes nothing, and an unreadable
  stored value is logged once at startup and read as automatic. The entry is bound through the same
  `ConfigFile` the profile store walks, so a configuration profile carries it like every other entry.
- **The picker is one row of the page's own vocabulary.** The current colour is a block beside its name
  (the palette's name, the hex text, or the automatic label), then the hex field, then the palette as one
  clickable block per Runtime palette entry, then Auto. What the player types is applied the moment it
  parses, so the live block and every marker move with it; text that is not a colour yet leaves what the
  player had and says so. One new `OnlineUiElementKind.ColorSwatch` carries a block — the same game button
  row the launcher uses, with the colour laid over the graphic it shows — and a block with no id is the
  preview, which reports nothing.
- **The palette has one source of truth.** `PlayerColorResolver`'s table now holds a colour and the name it
  is offered under; `PaletteValues` / `PaletteNames` are projections of it, and the index lookup
  (`TryGet`) is gone with the index. The picker reads both from the Runtime, and a test holds every name to
  its catalogue key (`prefs.color.<name>`) in both languages.
- **A translucent choice reads the same everywhere.** The free colour is the first thing that can produce
  an alpha below 1, so the two consumers that rendered the colour as a three-channel tag were aligned in
  the same change: the member list's identity line and the Home page's coloured name now write the
  eight-digit tag form the page's own status lines already use.
- **An edit belongs to the window it was typed in.** The field's text lives in the window state while it is
  being typed (the model carries it back, so box and model cannot disagree), the "not a colour yet" line is
  derived from that text rather than kept as a flag, and closing the window drops the edit.
- **Deleted in the same round.** The palette-index entry and its range validator, `ColorKeys` in the
  drawer, the colour dropdown and the `Action<int>` colour delegate (now `Action<PlayerColorValue?>`).
- **The pins moved with it, in the same change.** `OnlineUiColorPickerPinTests` is new (7 pins + 7
  real-source mutation rows, registered in its matcher); `OnlineUiWindowSurfacePinTests`'
  `EveryInteractiveControlReportsItsOwnId` now matches the current-id guard on the button listener;
  `OnlineUiConsolePageRemovalPinTests` and `AdapterCapabilityPortShapeTests` are untouched and green (no
  port was added — 14 ports / 19 members).

### Limits recorded with S3

- **How a block reads is the user's run.** The block is the game's own button row tinted, so the sprite's
  own colour multiplies the fill — whether eight of them read as a palette at the player's canvas scale,
  and whether the tints are recognisable, is a game observation.
- **The field is the game's integer row reused.** Its content type and character limit are set on the
  instance, but whether the caret, the typing and the blur-snap-back to the stored value feel right is a
  game observation.
- **A completed entry is one commit.** A value that is still being typed is never stored, and an entry
  that parses is stored and announced at once; whether that reads as "live" (rather than as a missing
  Apply control) is the user's judgement.
- **The S1 chrome reading is still pending**, so the picker's tints come from the CUO theme rather than
  from the game's own chrome colours.
- **Alpha is carried everywhere but proven nowhere yet.** `#RRGGBBAA` parses, every consumer now passes all
  four channels on (three tint their own graphics, two write an eight-digit tag), but whether a translucent
  marker or a translucent name reads well — and whether the game's TMP renders partial alpha inside a
  `<color=#RRGGBBAA>` tag — is the user's judgement.
- **The window still needs the adapter** (no canvas, no picker) — the trade S2a recorded, and the reason
  S4 owns the remaining IMGUI surfaces.

## What landed — S4 (2026-09-26)

The retirement pass. The stage's premise was that the input blocking built for an IMGUI-only UI needs an
item-by-item verdict once the surfaces it was built for are uGUI — and the first verdict was that one of
those items was not merely redundant but harmful. Self-check:
`docs/evidence/selfchecks/ui/online-ui-input-blocking-retirement-selfcheck.md`.

- **The defect the pass found: CUO's own guard covered CUO's own surface.** `OnlineUiSurfaceHost` creates
  CUO's canvas under the game's canvas and builds the launcher and the window as its children; both
  blocker sweeps in `OnlineMenuInputGuard` then walked `Object.FindObjectsOfType<Canvas>()` with no
  exclusion, added a full-rect transparent `Image` (`raycastTarget = true`) to every active screen-space
  canvas — CUO's own included — and called `SetAsLastSibling()`. Within CUO's canvas that blocker is the
  last child, so it draws over and raycasts before the launcher and the window: the click is consumed by a
  graphic with no handler. The modal opens the frame AFTER the window does (`OnlineUiHost.Update` reads
  the window's visibility before draining the click that opened it), so this was the normal path, not a
  race: with the window open, its tabs, its page controls, the colour field, its own × and the launcher
  were all unanswerable. The pass retires exactly that: the surface marks the root it builds
  (`OnlineUiSurfaceMarker`) and every sweep asks the marker, so a blocker meant for the GAME's UI can never
  land on CUO's.
- **The launcher enters the pointer census.** S2a recorded that the launcher's rectangle was on no
  input-blocking census: a middle-click over it pinged the world and a right-click there opened the
  in-world menu. The fact was already crossing the seam — the surface polls the launcher's rectangle every
  frame for the idle fade — so the same flip now also feeds `OnlineUiPointerCensus` (Runtime, pure), and
  both world input paths ask that one rule instead of keeping a list each.
- **One rule, two questions, one rectangle source.** `BlocksWorldPing` (the middle-click ping) and
  `BlocksWorldMenu` (the in-world right-click) share the facts — pointer over the launcher, pointer over
  the window, the IMGUI panels' rectangles, and the modal flag — and differ in exactly the way the two
  paths always did: a modal CUO surface owns the SCREEN, so no ping becomes a world ping anywhere, while a
  right-click outside the window's own rectangle still targets a player. The adapter's scoped blockers and
  the census are built from one method (`OnlineUiOverlay.CollectOverlayRects`), so a click cannot be
  blocked on one path and leak on the other.
- **The console's mutual exclusion is now explicit.** With the blocker no longer covering CUO's canvas,
  the launcher is clickable while the command console overlay is open — and the console is a modal surface
  that owns the input, so `ToggleWindow` refuses and logs (at information level, because the plugin's own
  default minimum is Information) instead of letting a launcher click open the window behind it. That
  refusal used to be an accident of the blocker.
- **A pointer fact is retracted when the view that reported it dies.** The launcher and the window report a
  FLIP only and a rebuilt view starts un-hovered, so `OnlineUiSurfaceHost.DestroySurface` queues a
  hover-left for each of them before dropping them: a census left holding "the pointer is over CUO's UI" is
  global and would block every world ping and every in-world right-click until the pointer happened to
  leave the launcher again. The independent review found that hole; the fix and its pin landed in the same
  round.
- **The mechanism audit, item by item.** What the IMGUI era left behind, and what each piece is for now:
  `SetOnlineUiModal` is the patches' gate (`PlayerCameraHandleInputPatch` returns false on it,
  `PauseHandlerTogglePausePatch` reads it) and stays; its full-screen blockers and its `AdaptiveButton`
  sweep stay for the GAME's canvases and controls, narrowed by the ownership rule;
  `SetOnlineUiScopedBlocks` / `OnlineUiBlockRect` / `OnlineScopedRaycastFilter` still serve the two IMGUI
  panels, which cannot be seen by uGUI; `SetOnlineUiEscapeSurfaceVisible` still serves the quick panel's
  non-modal ESC. Nothing was deleted from that set — the redundant part was the blocking ON the migrated
  surface, and the two facts the guard must never touch again are pinned.
- **Deleted in the same round.** `OnlineUiQuickPanel.Contains` — the census asks the panel's rectangle
  through the one rect list now, so the panel's own point test had no caller left.
- **The pins moved with it, in the same change.** `OnlineUiInputBlockingPinTests` is new (7 pins + 11
  real-source mutation rows, one Matcher registry); `OnlineUiSurfacePinTests`' two launcher-hover clauses
  became the census's launcher fact (same contract, one more reader); `OnlineUiBlockRectTests`,
  `OnlineUiLauncherFadeTests`' theme census and `AdapterCapabilityPortShapeTests` are untouched and green
  (no port was added — 14 ports / 19 members).

### Limits recorded with S4

- **That the click lands is a game observation.** The retired blocker's ordering argument is read from the
  code (last sibling, transparent graphic, the same premise the guard itself was built on), and the pins
  hold the shape — but whether the game's own controls answer again, at the game's UI scale, on the first
  real run is the user's.
- **The census facts are up to two frames old on the ping path.** The middle-click is handled in
  `OnlineUiHost.Update` BEFORE the frame's intents are drained, and the surface polls the pointer at the
  END of the frame, so a middle-click within about two frames (~33 ms) of arriving on the launcher still
  pings; the leaving direction is one frame. The right-click path runs in the IMGUI pass after `Update`, so
  it sees the same frame's facts. The IMGUI panels' rectangles are read live in the same call.
- **The ownership rule is opt-in per root.** The surface marks the root it builds; an ACTIVE CUO canvas
  built elsewhere without the marker would read as the game's and be blocked. Nothing is missed today — the
  only other CUO canvas, the S1 probe's, is `root.SetActive(false)` from its first statement, so
  `FindObjectsOfType<Canvas>` never sees it.
- **Whether a CUO control could ever be an `AdaptiveButton` is not decidable from this tree** (the game's
  prefabs live outside the repository), so the third sweep's ownership clause is the rule applied uniformly
  rather than a fix for an observed object.
- **The context menu keeps its last rectangle while the console is open** (its bounds are only written while
  it is drawn), so the census can block a right-click there; the menu is not drawn in that state and its
  click path is gated on the console being closed, so it is not a reachable input path.
- **The console-versus-world-menu asymmetry is the caller's gate.** The census deliberately does not count
  a modal surface as "the world menu is blocked here" (the IMGUI window's behaviour); while the console is
  open the context menu is not drawn and the window and quick panel are closed, so the reachable states
  are the intended ones — but a future surface that drew the context menu while the console is open would
  find the census permissive outside the panels, and that gate is where it would be answered.
- **The guard pin's census counts the sweeps that exist.** It requires every current sweep to ask the
  ownership predicate; a THIRD sweep added later that never asks it would not raise the count and would
  not be caught (declared in the pin's own coverage note).
- **The ticket's goal is not reached yet.** The quick panel and the player context menu are still IMGUI
  panels of the flat theme, and the world-space overlays still draw with the IMGUI skin's font: the
  player-facing art ask stays open until S5 and S6 land, which is why this ticket stays in progress.
- **The S1 chrome reading is still pending**, so nothing in this pass used it — the retirement depends on
  no runtime reading at all.

## What landed — S5 (2026-09-26)

The last two player-facing IMGUI panels are controls of CUO's own surface, and the machinery that existed
only because they were IMGUI retired in the same round. Self-check:
`docs/evidence/selfchecks/ui/online-ui-panels-selfcheck.md`.

- **One panel view serves both.** `OnlineUiPanelView` (GameAdapter, `OnlineUi/`) is the window's shell
  without the window: the game's own row prefab gives it the frame's sprite, `Image.type` and
  pixels-per-unit multiplier and every label's font, its rows go through the same
  `OnlineUiWindowRowView` / `OnlineUiControlView` / `OnlineUiRowLayout` machinery the pages use, and it
  reports what the player does as the same intents. It is built twice on the surface — the quick panel and
  the player context menu — with the two hover kinds its caller hands it, because each panel is its own
  fact in the census. The game-row template reader it shares with the window moved into
  `OnlineUiControlFactory.ReadRowTemplate`, so the game's art is read in one place.
- **The panels are models, not draws.** `OnlineUiQuickPanel` (docked bottom-right, width 340 — the IMGUI
  panel's own rect) and `OnlineUiPlayerContextMenu` (at the click point, width 240) build
  `OnlineUiPanelModel`s; the menus, the target selectors, the eligibility rules and the two pickers
  (`QuickPanelTargetPicker`, `RemoteTargetPicker`) are unchanged. Their rows come from the SAME member card
  the Players page renders, through `OnlineUiMemberListDrawer.Build`, so eligibility is answered once.
- **One action table for three surfaces.** `OnlineUiOverlay.BuildSurfaces` clears one table, lets the
  window and both panels register into it in the same frame, and `Apply` dispatches an intent to the
  registration that produced its control (`OnlineUiWindow.Apply` moved up with it). Each panel namespaces
  its ids (`quick.`, `menu.` — `OnlineUiPageBuilder` gained the prefix), so one surface's click can never
  be applied to another's control.
- **The pointer census lost its geometry.** All four facts — launcher, window, quick panel, context menu —
  are the surface's own polls now, reported as hover flips and pushed into `OnlineUiPointerCensus`; the two
  questions are parameterless, `OnlineUiBlockRect` and the adapter's `OnlineScopedRaycastFilter` are
  deleted, and `INativeInputBlocker` lost `SetOnlineUiScopedBlocks` with them (14 ports / 18 members,
  `AdapterCapabilityPortShapeTests` re-pinned in the same change). The one exception is by design: the
  context menu's own click-away close reads the census's menu fact instead of a rectangle of its own.
- **The point-anchored panel is placed by a Runtime rule.** `OnlineUiPanelPlacement.ForPointer` clamps the
  menu's corner into the screen (the pointer offset, both edges, and a panel too large hanging from the top
  so its first rows stay visible) and is tested without Unity; the adapter lays the panel out first
  (`LayoutRebuilder.ForceRebuildLayoutImmediate`) so the rule clamps against the real height.
- **The surface finally covers the game's canvas.** A nested canvas is not resized by Unity, so CUO's
  canvas rect is now set to stretch the game's own — without it, "the launcher's top-right corner", "the
  window's centre" and the quick panel's dock were all placed against an arbitrary rect rather than the
  screen. This is the premise S2a's rects already assumed; it is stated and pinned here rather than left
  to be discovered in play.
- **Deleted in the same round.** The scoped-block mechanism (`SetOnlineUiScopedBlocks`, `OnlineUiBlockRect`,
  `OnlineScopedRaycastFilter`, the guard's scoped sweep and its `ScopedBlocksEqual`),
  `OnlineUiOverlay.CollectOverlayRects`, the panels' own rectangles (`OnlineUiPlayerContextMenu.Contains` /
  `Bounds` / `_lastRect`, `OnlineUiQuickPanel.Bounds` / `_rect` and the IMGUI panel's fixed size — the
  surface owns the rect each panel occupies now), the IMGUI member card (`BuildImgui`, `DrawImguiButton`),
  and the theme's now-unused panel frame and styles (`Panel`, `PanelLight`, `Border`, `DrawBackground`,
  `DrawFrame`, `CloseButton`, `Tab`, `Label`, `Section`) — the console overlay is the only themed IMGUI draw
  left, which is what `OnlineUiLauncherFadeTests`' census now pins (one blended rectangle, a ceiling).
- **The pins moved with it, in the same change.** `OnlineUiPanelSurfacePinTests` is new (10 pins + 20
  real-source mutation rows); `OnlineUiInputBlockingPinTests` gained the panels' fact pins and the
  "retired rectangle API stays retired" tree scan (9 pins + 16 rows); `OnlineUiPointerCensusTests` was
  rewritten for the parameterless rule; `OnlineUiPanelPlacementTests` is new (7 cases);
  `OnlineUiSurfacePinTests`, `OnlineUiWindowSurfacePinTests`, `OnlineUiLauncherFadeTests`,
  `AdapterCapabilityPortShapeTests` and `OnlineMenuInputGuardContractTests` were re-anchored (the last also
  gained a negative: the guard must not carry a scoped setter again); `OnlineUiBlockRectTests` was deleted
  with its type.
- **The independent review found one real defect in the first cut, fixed in the same round.** The placement
  clamp passed a screen-pixel pointer beside canvas-unit sizes, so it held only at a canvas scale of 1; the
  pointer is converted into the canvas once and the whole rule is asked in the canvas's own units now, with
  a mutation row that fails if the two are mixed again.

### Limits recorded with S5

- **How the panels read, and whether the click lands, is the user's run.** No test in this tree
  instantiates a `GameObject`: whether the game's own row prefabs behave inside a content-sized panel,
  whether the docked quick panel and the menu at the pointer read as this game, whether the wheel/typing/
  click reach them at the game's UI scale, and whether the menu's own corner is where the player expects
  are all game observations.
- **The canvas rect change is a premise fix, not a measured one.** Stretching CUO's canvas over the game's
  is what makes every anchored control mean what S2a/S2b/S5 say it means, and it is pinned — but whether
  the game's canvas rect (and its scale) is the one the player sees is a run observation, and the change
  lands under the already-deployed launcher and window as well.
- **The menu's height is read after a forced layout.** The clamp needs the panel's own height and a
  `ContentSizeFitter` writes it at the end of the frame, so `PlaceAtPoint` rebuilds the layout immediately
  on every frame the menu is up. That is a small synchronous cost per frame while the menu is open, chosen
  over a one-frame jump.
- **The placement rule reasons in the canvas's units, not in pixels.** The review's catch: the surface is
  scaled by the game's UI scale, so the clamp is asked with the pointer converted into the canvas once, the
  panel's own laid-out size and the canvas's bounds — which makes the margin and the pointer offset scale
  with the UI rather than staying a fixed pixel count (a small, deliberate difference from the IMGUI menu,
  which clamped in pixels).
- **The quick panel's drawn size is its content's now.** Its width and dock are the IMGUI rect's (340, 16
  from the corner), but its height follows the rows instead of the fixed 420 the IMGUI panel reserved, so a
  short panel hugs its content and a long one grows upward from the dock.
- **The panels need the adapter**, exactly as the window does: no surface, no canvas, no panels — the trade
  S2a recorded.
- **The quick panel's layout is no longer hand-wrapped.** The IMGUI panel put up to four targets on one line
  and the rest one per line; the surface wraps them by the Runtime's own rule, which is a slightly
  different (and more regular) shape for five or more candidates.
- **The S1 chrome reading is still pending**, so the panels' tints are the window's tints, not the game's
  own chrome colours.
- **The context menu keeps its own pointer fact one frame old**, like the window's: the poll runs at the end
  of the frame that pushed the model, so a menu that appears under the pointer reports the hover on the
  following frame. Its click-away close is judged against that fact.
- **The ticket's goal was not reached by this stage.** The world-space overlays (nameplates, off-screen
  arrows, the network HUD, the location pings) still drew with the IMGUI skin's font: **closed by S6**, which
  moved them onto the game's own canvas and its font asset — see `## What landed — S6`.

## What landed — S6 (2026-09-26)

The last player-facing IMGUI face is gone: the nameplates, the off-screen arrows, the network readout and
the location pings are labels of the game's own font on CUO's canvas, and the code that drew them —
`OnlineUiOverlay`'s four drawing members and the whole of `LocationPingOverlay` — retired with the move.
Self-check: `docs/evidence/selfchecks/ui/online-ui-world-overlay-selfcheck.md`.

- **The plugin builds markers, the surface places them.** `OnlineUiOverlay.BuildWorldOverlay` returns an
  `OnlineUiWorldOverlay` — the readout plus one `OnlineUiWorldMarker` per remote player in the world and per
  live ping — which rides the frame as its sixth member. Every input of that model is a runtime fact the
  plugin already read (who is in the world, the head anchor through `IPlayerAnchorQuery` with the body
  position as the fallback, the chosen colour, the distance text, the ping's mark and its fade), while the
  projection belongs to the surface, because only the adapter may reach the camera. A marker's two forms
  travel as text (`OnScreenText` / `OffScreenText` / `Glyph`), so the label a player reads is composed where
  the translations live.
- **The projection is converted into the canvas once, and the whole rule is asked in canvas units.** A world
  point goes through `Camera.main.WorldToScreenPoint` and then
  `RectTransformUtility.ScreenPointToLocalPointInRectangle` against the surface's own layer; the Runtime's
  rules (`OffScreenArrowGeometry.Place`, `NameplateLayout.AboveHead`, `OffScreenArrowText.Glyph`) are asked
  with that layer's rect, a 52-unit margin and the marker's own size. Mixing screen pixels with canvas units
  is the defect the S5 review found in the panel clamp, and here it is held by a mutation row from the first
  cut rather than after a review.
- **One arrow rule instead of two copies.** `OffScreenArrowText` (Runtime, pure) holds the four-way glyph
  switch. The two IMGUI surfaces each carried their own copy of it; both now ask the one rule, and the
  duplicated switch is gone rather than moved.
- **The labels take the game's typography.** The view reads `OnlineUiControlFactory.ReadRowTemplate` for the
  font asset and the size ladder and builds every label from them (`Default` for a nameplate, `Muted` for an
  edge label or the readout); only the two GLYPH sizes are the view's own constants, because a symbol is not
  text. This closes the art ask the ticket opened with.
- **The fit and the marks are stated, not inherited.** Each label is one line with auto-sizing off and
  overflow rather than a clip or an ellipsis (a name the player cannot read is worse than one that spills
  past its box), and every mark goes through a check of the game's own font asset
  (`TMP_FontAsset.HasCharacter`, fallbacks included): a mark the asset cannot draw is replaced by its ASCII
  stand-in (`^ v < >` for the arrows, `*` otherwise) with one warning per mark. Which glyphs the game's asset
  carries is a run fact; the fallback is what keeps a marker readable either way.
- **The one silent branch is observable.** A marker the canvas cannot map is skipped (see the pool below)
  and reported once, at Warning; a frame with no main camera is the ordinary pre-run state and is reported
  once, at Debug — the two branches that could otherwise make a marker vanish with nothing.
- **No input, and the two suppression states survive the move.** The layer is a bare `RectTransform` with no
  graphic, every label refuses the raycast and the view reports nothing back, so the pointer census and the
  two world input paths are exactly as S4 and S5 left them. The models are suppressed in the two states the
  IMGUI pass returned before drawing them in — while the start gate owns the screen, and while the command
  console is open. The console half was **not** in the first cut: pushing the frame from `Update` instead of
  drawing in `OnGUI` silently showed nameplates over the open console, and the second mutation row of that
  pin is what holds it now.
- **One deliberate change of order, recorded.** IMGUI renders after every canvas, so the old overlays drew
  OVER the window and the two panels; the migrated labels draw BEHIND CUO's own panels, because the layer
  puts itself first among the canvas's children. A nameplate over an open window was never intended, and the
  ordering is pinned rather than left to taste.
- **Deleted in the same round.** `LocationPingOverlay` (the file), `OnlineUiOverlay`'s `DrawNetworkHud` /
  `DrawNameplatesAndArrows` / `DrawNameplate` / `DrawOffScreenArrow` / `ToColor` and its nameplate/arrow
  font-size constants, and `OnlineUiTheme.Status(Color)`, dead with the labels that used it. The theme's
  IMGUI draw census does not move: the console overlay is still the only themed rectangle.
- **The pins moved with it, in the same change.** `OnlineUiWorldOverlayPinTests` is new — 13 facts and 26
  real-source mutation rows, covering the plugin's model build, the surface's wiring, the game's typography,
  the label boxes and the fit/fallback policy, the Runtime-units placement, the no-input shape and the two
  world input paths, the draw order, the two suppression states and the ping's own mark and fade;
  `OnlineUiSurfacePinTests`' frame-push anchor gained the sixth member and the suppression expression; the
  Runtime half is covered by `OffScreenArrowTextTests` (3 facts + a four-case theory) and
  `OnlineUiWorldMarkerTests` (7 facts). No port was added (14 ports / 18 members), the wire is untouched
  (protocol 43), and `OnlineUiLauncherFadeTests` is untouched and green.

### Limits recorded with S6

- **How the markers read is the user's run.** No test in this tree instantiates a `GameObject`: whether the
  names are legible at the game's UI scale, whether the edge arrows and the top-left readout sit where the
  player expects, and whether the migration reads as this game at all are game observations. The marks
  themselves have a fallback now (an ASCII arrow or `*`, with a warning), so a font asset that carries none
  of the five glyphs degrades instead of drawing nothing — but which of them it carries is still a run fact.
- **The overlays now need the adapter**, exactly as the window and the panels do: no surface, no canvas, no
  nameplates — the trade S2a recorded, extended to the last player-facing face.
- **The unit change is a deliberate difference from the IMGUI overlay.** The old markers clamped in screen
  pixels and drew at fixed pixel font sizes (a nameplate at 15, an edge label at 13); the migrated ones are
  canvas units throughout, and their sizes come from the game's own type ladder — the body size for a
  nameplate and two below it for an edge label or the readout, i.e. 14 and 12 on the reader's fallback path.
  So the margin, the boxes and the text all scale with the game's UI scale, the text is a size or two
  different from what the IMGUI overlay drew, and there is no auto-sizing: whether that is the right
  apparent size at the player's `PlayerCamera.uiScale` is a run observation (S1's reading is still pending).
- **A point behind the camera is projected mirrored**, exactly as the removed IMGUI overlay projected it,
  and the geometry then pins it to an edge with a direction the player may not expect. One difference the new
  path adds: the point must also be mappable into the canvas, and a point the canvas refuses hides that one
  marker for the frame (reported once, at Warning) instead of pinning it — the old path had no such step.
  Whether a mirrored point is refused depends on the canvas mode and cannot be settled from this tree.
- **The overlay draws behind CUO's own panels but over the game's UI**, because it is a child of CUO's
  canvas (sorting 30000). Mod windows (`ModUiDrawing`) are IMGUI and therefore still draw over everything,
  including the markers.
- **The marker pool is per-frame and unbounded.** One marker item is built per marker the model carries and
  kept for the next frame (a player leaving the roster hides their item rather than destroying it); the count
  is bounded by the roster plus the live pings, and a session with a very large roster holds that many label
  pairs. The pool's own reuse protocol (hide, hide-the-glyph, re-show with a new kind) is held only by the
  pin's textual checks: no test in this tree can build the labels it drives, so a stale glyph or a stale size
  would have to be caught by a game run.
- **The start gate and the command console remain IMGUI surfaces.** The console was decided in S4 (a
  developer surface with a text input); the start gate's own overlay is not part of this ticket's stages and
  is therefore unchanged, which leaves the Online UI's art ask closed for the surfaces this ticket names and
  not for those two.
- **The S1 chrome reading is still pending**, so the readout's two colours are still the CUO theme's
  (`Muted`, `Positive`) rather than the game's own chrome colours.

## What landed — the colour block's fill and width (2026-10-14)

Batch `20261014-a` rejected the ticket on the colour picker: the blocks did not read as a palette and measured
18.0 units against the 88 its drawer declares. Both halves were read before they were touched, in batch
`20261015-a` (probe in `20261015-a`):

- **The sprite carries no colour to show.** `uiBlockNano` is 16×16 with a border of `1,2,1,3` and a body of
  `0,0,0,1` — opaque BLACK, sampled off the asset's own texture. Laying a colour over the row's graphic
  therefore colours the light border and multiplies the black body by the colour, which stays black: the user's
  reading of "only the button border colour, the middle transparent" is that body.
- **The declared width never reached the element.** Every palette block measured `GameSettingLanguage(Clone)
  rect = 18.0 × 36.0` with a `LayoutElement` of `w=-1/-1/0` — the drawer's `SwatchWidth = 88` (and the preview's
  `PreviewWidth = 64`) was used for the wrap and for nothing else, because `LayOutRow` returned early for an
  element that IS its own control, and the width such an element actually got came from the caption group the
  factory puts over it: its own padding (9 + 9) plus a caption of zero — 18, to the decimal.
- **The block is the game's own row with the colour laid INSIDE it.** `OnlineUiControlFactory.SwatchFillOn` keeps
  the game's sprite untinted as the frame — the treatment the window's frame and the panels already use — and
  lays a solid fill inside it, inset by `FrameBorder`, which is what the colour is written to and what refuses
  the raycast (the row itself answers the click; a block with no id reports nothing).
- **An element that is its own control declares its width.** `OnlineUiRowGeometry.LayOutRow` writes the model's
  width onto the element when there is no control inside it, so a block is 88 units wide and the preview 64, as
  the drawer declares. Every button-like element takes that rule with it — a page button, the `Auto` control, and
  the window's tab row, which now routes its tabs through it (`OnlineUiWindowView.ApplyTabs`) instead of leaving
  the model's `TabWidth` floor unread. The review of the same cycle found the tab clause and the code
  disagreeing, and that fix is what the layout ticket's own finding below is about: the strip fits in Chinese and
  overflows in English, and the ticket now carries that as its failing row.
- **The third rejected row, and the picker's own frame.** The row that failed was "the picker fits the page it
  is drawn on": the earlier capture caught the palette row at the page's bottom edge with `Auto` below the fold.
  With the declared widths the picker reads as one block — the preview, the hex field, the eight blocks and
  `Auto` all fit in the same viewport when scrolled into view. The row fits on one line (8 × 88 + 7 × 4 = 732 of 984 units).
- **The pins.** `AColourBlockIsTheGamesOwnRowWithItsColourInside` (renamed from `…Tinted`) holds the fill, the
  untinted frame and the call site, with three mutation rows; the sibling ticket owns the element's own width
  write.
- **Limits.** Whether eight blocks read as a palette and whether the fill's edge reads as the game's own border
  at the player's canvas scale are the acceptance run's judgement. The sprite's own left border is ONE texel
  (`1,2,1,3`), so the two units `FrameBorder` leaves clear show a thin dark seam along a block's left edge inside
  the fill — visible as a hairline at higher magnification, and what the run's frames must judge.
- **What the width change moves on the surfaces this cycle did not photograph.** A button-like element now takes
  the width the rule declares instead of the width its caption group measured (its own 9 + 9 padding), so the
  buttons of the Home, Players, Worlds and Network pages, the member card, the quick panel and the player context
  menu are wider than they were. The batch that re-judges these tickets photographs those pages and the two
  panels, because the change is on every page and only Admin and Preferences were captured in the fix cycle.

## Non-goals

- Not a mod-facing UI API and not a window framework for other mods' windows.
- Not a change to the game save, the session, the wire or any gameplay behaviour. A local UI preference
  is in scope — see the scope call above.

## Verification by build

- **2026-10-01, build `cdc604cdf`**. Cases — 1 reserved for judgment, 1 unverified, 1 passed. Judgment reserved — The surfaces read as this game — panel shapes, palette, typography, control look. The run examined all six pages. Unverified — Choice controls behave like real controls — opens, tracks the pointer, closes on click-away, Escape and selection; the colour input takes any colour. Proven: the list opens over the whole window; a selection applies (log level 2→3→2, language zh→en); the colour field takes an arbitrary value (`#40FF80` read back). Not proven: pointer tracking, click-away close and Escape close — this run has no pointer or OS-key path. The launcher's fade read `0.12` and toggled (`window.close` + `open-window`).
- **2026-10-14, build `16c0d6034`**. Cases — 3 failed. Failed — The colour picker's palette blocks read as a palette of colours. Failed — A block's own size is the size the drawer declares. Measured from by (the batch's own measuring script): the CUO window's own frame edges span 666 px, which is the 1000 units `OnlineUiWindowLayout` declares, so the frame measures **0.666 px per unit**. The palette row's blocks then measure **12 px = 18.0 units** wide each. Failed — The picker fits the page it is drawn on. In the palette row is the last visible row of the page's area and the `Auto` control the drawer adds below it is not visible at this window size; the row reads as cut off rather than as a picker.
- **2026-10-15, build `5279880bf`**. Cases — 3 passed. Passed — The colour picker's palette blocks read as a palette of colours. Passed — A block's own size is the size the drawer declares. The picker fits the page it is drawn on. Nothing is clipped and the row no longer sits at the fold.
