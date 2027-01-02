# Online window: the session's own panel

The window that shows who is in the session and lets the player reach the session surfaces.

## What the player does

Opens the session window, reads who is in the session, and moves between its pages: the lobby (who is here, join or leave),
the network (the connection's own state), the administration page (the host rules a player may read) and the world pages.
The player expects the window to show the session as it is, and the controls it offers to be the ones that apply right now.

## What it is

A CUO panel drawn on the game's canvas, built from one action table per frame, with one page visible at a time. Its pages
are the session's own facts, not the world's.

**Six permanent tabs and one conditional tab.** `Plugin/OnlineUiWindow.cs` always builds `Home`, `Players`, `Network`,
`Admin`, `Worlds` and `Preferences`. `BuildTabs(page, layouts.Count > 0)` also shows `Mods` when an installed Mod
provides a layout. Losing the last layout switches an open Mods page to Preferences.

## Rules and states

- **Admin → Joining with mods.** A host sees the outcome for a mod that
  lists different game functions on the two installations. Allow the
  join, allow it and log a warning on the host, or block the join.
  Members see the same choice in their own language. Both views explain
  that the check compares declarations for shared mods at join time.
  A blocked guest sees the mod name and what each side declared.

- **Admin → Spectating.** The host chooses ordinary observation, free movement
  and the followed player's effects and sounds. Members see the same values
  read-only. Hovering explains when each applies. The [spectator HUD](../mechanics/spectator.md)
  shares the sleep panel's anchor so a sleeper can return or wake without
  covering either action. The status strip names the teammate or gives free
  camera movement keys.

- **Preferences → Language.** Keep this first, directly above colour vision.
  Switching languages updates the open page and preserves the colour map.
- **Preferences → Colour vision.** Choose Original (off), Red to violet or Green to teal. Compare
  the preview swatches or look at the scene. The choice takes effect immediately and stays on
  this client. Apply the same luminance-preserving
  map across the game view after its own effects. Keep the menus readable and leave all cue
  geometry, timing and visibility alone. A neutral white dot may remain hard to see.
  See [world colours and balance checks](../../backlog/done/world-colour-filters.md).
- **Preferences → Player colour.** Random and the eight swatches apply a
  colour with one click. The current swatch opens an editor above and to
  its left, clamped to the screen. Drag the hue strip or the saturation
  and brightness field to preview. Use the RGB steps for exact values.
  Preserve any opacity set in the hex field. Release saves and shares the
  selection once. Escape cancels a pending drag and closes the picker.
  A click outside dismisses it without operating the control underneath.
- **Preferences → Performance recording.** Keep manual start/stop, the automatic switch and
  threshold in fixed rows. While playing, put a small stop-and-save control below the launcher
  without moving it. The console holds the trigger, impact, opt-out and file details. Only the
  completion or error headline reaches the activity feed. During long stalls a temporary Windows
  notification-area icon can stop that specific segment independently of Unity. Resume monitoring
  on the next heartbeat. See [observability](../cross-cutting/observability.md).
- **Home and Network follow the live transport.** Before connection they follow the selected form. Home shows
  the role once, then the owner when connected. Before connecting, the mode buttons stay above
  both forms. Steam account and lobby availability appear after the Steam actions. Switching
  modes preserves the two forms and keeps errors with the relevant transport. IP direct shows the
  bound listening port on the host and the dialled host port on the guest. Disconnect clears both the session port and the last measured round trip.
  Forwarding can make these two ports different. Neither comes from the last saved form.

- **When the adapter's install refuses, the window's Home page says what this game update broke, in the reader's
  language.** The refusal publishes the failing REQUIRED capabilities by id (`PatchInstallLifecycle.RefusedCapabilityIds` →
  `IGameAdapter.RefusedCapabilityIds` → `IAdapterCapabilityQuery`); the window owns the wording, turning each id into the
  `capability.<id>.title` key through `Runtime/OnlineUi/OnlineUiCapabilityTitles.cs`, and renders `home.adapter_refused` in
  red above the connection details: "CUO cannot start multiplayer: this game update broke {0}. Everything else in the game still
  runs." A hook no capability claims reads as the unclassified-system line rather than vanishing, an OPTIONAL capability's
  failure degrades alone and never shows the line, and a healthy install answers an empty list. The normal installer reads
  real verification failures, not the old `CUO_FAULT_CAPABILITY` acceptance switch. Measured 2026-11-18 with the then-existing
  test switch: the first build interpolated the catalog's English titles, so the Chinese line
  carried "Medical treatment, wounds and the remote medical view" verbatim; the ids-and-keys split is the fix.
- The window has no page for the console: the command surface is its own overlay, and the window does not duplicate it.
- The Players page lists each member once, with identification, connection status and host-only moderation. Gameplay actions stay in the [world menu](member-menu.md) and HUDs. Sleep coordination and voluntary waking live in the independent sleep HUD. Only the local owner may wake their own ordinary nap early; the host-owned `allow_voluntary_wake` rule and the body's nap/forced-sleep source are rechecked at the native action. A denied ordinary-nap action uses the game's floating alert, while forced sleep has no wake action.
- **A setting reads like one of the game's own settings rows.** Only section headings receive a gray fill.
  Ordinary labels and controls have no row-level fill or frame; each control keeps its own native frame.
  Labels lead from the left and associated controls or read-only values finish at the row's right inset.
  Text-only hints, spacing and rows of already-framed buttons stay unboxed. The Runtime shading rule and
  adapter draw a heading frame without taking pointer input.
- The first frame of a different tab starts at its top. The shared scroll view keeps its position while the same
  page updates; `OnlineUiWindowView.ApplyTabs` stops motion only when the selected tab id changes.
- **Admin → Rule templates.** The active host can name the current multiplayer rules,
  compare a saved set with the current session and apply the displayed changes. Replacing
  a template saves the current rules into that slot. Deleting it leaves live rules alone.
  Both actions ask for confirmation. Closing the window or leaving Admin cancels pending
  actions. The template list stays out of the ordinary rules and member list. Only rows
  from the host rule census go into a template. Personal settings, individual grants
  and bans stay with their owners.
- **Admin shows four permanent groups:** access and permissions, player interactions, run and layer settings,
  death and respawn. Each header counts changed settings among the rows the reader can see. The comparison is
  against a fresh install, never the previous lobby, the reader's local configuration or the fallback for a
  malformed value. `Runtime/OnlineUi/OnlineUiHostRules.cs` uses `HostRuleSet.FromOptions(new HostRulesOptions(), new RespawnOptions())`
  and compares numbers before rounding. If rounding would hide a difference, both views display the exact
  value instead. Grouping does not reorder command completion.
- **Players owns membership and bans.** Only an active host sees kick, ban and unban actions.
  A ban retains its display name on the host until unban. Only the ID decides access.
  Hide the section when it is empty.
  The host can grant or revoke current
  cheat access and separately choose whether to grant cheats automatically in future games. A dedicated
  permission row shows both states below connection details. Hover help explains that the automatic
  setting applies on future joins and world loads and only affects cheat commands. The row indicates when
  the host has disabled member cheats. The host can prepare grants while the switch is off. A grant or revoke is announced to current
  members after a successful edit. Automatic grants use the verified identity. Steam uses the account ID,
  and IP direct uses the authenticated, stable identity derived from its signing key. A remembered member can
  join before or after Continue. These controls require a completed
  handshake and a verified peer. The host is outside the member grant list. A guest sees the announced session
  grant and switch on their own row, with a waiting message until both arrive. Names and IDs remain above
  the action row when buttons change width. A guest never sees the host's list of automatic
  grants. A saved character does not carry grants across accounts or transports.
- **A permission edit reports failure where the host performed it.** The row re-renders the updated state
  after success. If the member left or the operation failed, the host sees a localized recovery message
  instead of a silent no-op.
- The active host sees **Reset** only beside a changed rule. It writes that rule alone through the same
  `HostRulesConfigEditor.TrySet` as an edit. For a numeric setting the button occupies a slot next to the
  name. `OnlineUiRowModel.WithSettingAction` keeps the slider and field at stable indices when the button
  appears, because `OnlineUiViewSource.Sync` rebuilds a slot whose control identity changes. Members see the
  announced value and, when different, its default on the right of a read-only row. Until the first announcement
  `Plugin/OnlineUiAdminDrawer.cs` reads `ctx.AnnouncedRules.Current` and shows `admin.waiting` if absent.
  Only implemented rules appear in the editor, the announcement, templates and command suggestions.
- A page shows the facts it owns and offers the controls that apply to them; a control whose action does not apply is not
  offered rather than offered and refused.
- The window's pointer handling never blocks the game's own input outside its own rect, and its own controls are reachable
  while the world is being played.
- A modal captures native buttons once on open. A title button created later checks the modal
  at its input handler, so opening a window over a live world needs no per-frame scene search.
  Closing the window restores the original controls subject to the current role's restrictions.
- Opening a modal clears the local body's movement direction while native camera input is suspended. Releasing a
  key in settings leaves the character at rest on close. Physics still owns velocity and knockback.
- The status line reads the transport and role together after a click. Joining an IP host must never announce a Steam lobby.
- **The window may be dragged almost anywhere, but its TITLE BAR must stay grabbable.**
  `src/CasualtiesUnknownOnline.Runtime/OnlineUi/OnlineUiWindowDrag.cs` gives the constraint and the defect behind it: "the one
  grab target is its TITLE BAR, not the frame at large", and the earlier rule that kept "a strip of the frame on the canvas
  on every side … at the top edge was the wi[ndow's] bottom: the title bar ended 411 screen pixels (616 canvas units) above
  the canvas and the window could not be grabbed again".
- **Keep the depth scale clear.** The launcher and network readout share the top-right anchor. On the game canvas
  they reserve a fixed strip for the moving depth indicator. Opening chat hides the world readout and leaves the launcher in place.
- **The launcher fades because the player stopped using it, and the fade is a pure function of (now, hovered).**
  `OnlineUiLauncherFade.cs`: the top-right launcher "is opaque while the player is using it and settles to a translucent floor
  after an idle window, so an untouched launcher stops covering the play area", and the rule "derives the alpha from (now,
  hovered) alone, so every draw pass on the same frame returns the same value: an IMGUI frame draws a Layout pass and a
  Repaint pass, and a rule that accumulated deltas would count the idle time twice and flicker between the passes".
- **The viewport owns the frame.** `OnlineUiWindowView` attaches `CreatePageBox(viewport, ...)` to the fixed mask.
  `OnlineUiSettingsScrollbar` clones the game's vertical bar from `Special/SettingsMenu` and binds it to the page's
  `ScrollRect`. The page reserves its gutter even when the track is hidden, so showing the bar cannot rewrap the page.
  The cloned bar drops the fixed vertical handle padding: the fraction of the track covered by the handle is the
  fraction of content in view. The settings menu itself is never instantiated.
- **Dropdowns use the game's own settings control.** `SettingsMenu.cs:104-112` calls `Utils.Create("Special/GameSettingDropdown", this.content)`
  and populates `TMP_Dropdown`. The live prefab has a scroll view but no scrollbar. CUO binds the same settings bar to
  that view. The template starts at one item so TMP measures the real options. A second click, an outside click or
  Escape closes the list; Escape closes the window only when there is no list to dismiss. The list follows its
  field as the page scrolls and closes once the field is completely outside the viewport.
- **The world pages own the archive's two destructive verbs, and they ask twice.** "Delete this save point" and "Delete this
  run" are the player's, not a console's: the first click arms, the second confirms with the thing named (kind · time · size,
  never a file name); the newest save point and the run in play are refused, and the refusal is shown on the status line.
  The library's verbs are `IWorldLibrary.TryDeleteBackup` / `TryDeleteWorld`; the repository resolves a save point by name
  inside that world's own folder and a run by its validated id — a caller string never becomes a path. The [delete rule](../../backlog/done/save-backups-overwhelm-the-archive.md)
  says "the last save point and the newest one are refused". `WorldRepository.DeleteBackup` checks the current order
  on disk even if the window was showing an older list.
- The Worlds tab shows save points once, immediately under the expanded run. An archive row offers restore and,
  except on the newest recovery copy, delete. Only one action
  awaits confirmation: `OnlineUiWindowState.PendingWorldAction` identifies the operation, run and archive. Changing
  the expanded run, reloading, leaving the tab or closing the window cancels it. `OnlineUiWorldsDrawer.ReadBackups`
  reads sizes with the listing, not on each draw.
- **Guests can browse local worlds and save points without writing to disk.** The window and `WorldLibraryService`
  both use `IWorldLibrary.CanManage`: only hosts and offline players can change the Continue target or retention,
  restore a save point, or delete a save point or run. Becoming a guest clears a pending confirmation. The restore
  pump checks the role again and discards a queued request if it is no longer allowed. Guest listings and Continue
  lookups skip `WorldCatalog`'s index repair; hosts and offline players keep the normal recovery path.
- **A page's nested block steps in as a row fact, not as spaces in a label.** `OnlineUiRowModel.Indent` is the model's own
  field and the adapter draws it as one layout spacer at the head of the row's first line: a label takes the row's
  remaining width, so a label-as-spacer pushes the line's neighbours to the right edge (measured 2026-11-08 on the save
  points).
- An action taken from the window is host-validated where it acts on the session, exactly as the same action from a
  command would be.

## Optional mod tabs

A mod can register a dedicated tab for a complete local task. Tab order is stable
while registered. A narrow tab strip scrolls horizontally. Opening a tab from its
shortcut selects it directly and repeating the shortcut closes the window.
Short settings sections stay on the shared Mods page. For a visual choice,
show the alternatives side by side with their names and current selection.
The Skin Sync gallery opens a private detail view. Optional adjustments return
to that preview. Apply publishes the result to participating members. Back
returns to the same gallery position without publishing pending edits.
A visible image request must never count as selecting an item. See the [skin workflow](../../en/start/install-and-play.md).

## Refusals

| Condition | The player reads |
|---|---|
| a REQUIRED capability's patch did not install (a game update broke a vanilla system) | the Home page's red line: "CUO cannot start multiplayer: this game update broke {0}. Everything else in the game still runs.", naming the systems |
| an action needs the host and this player is not the host | the control is absent or the answer names the missing permission |
| a guest opens Worlds | `worlds.host_only`: "Only the host manages worlds; a guest never writes a world archive." |
| the session ended while the window was open | the window reports the session's state |

## Who judges

The window draws session facts it is given. Any action that changes the session is the host's to validate.

## What travels

Membership, host rules and network state, as the session already carries them.

## What the player sees and hears

A compact window with pages, listing the party and the session's state, opening and closing without interrupting play.

**Design guidance for settings and actions.** Players should be able to decide whether to act
without trying the control first. Keep the label clear. Where the outcome depends on another
setting, a permission or a time limit, use a short hover hint to explain the dependency.
For example, the host needs to understand both conditions for a member to run cheat commands
when looking at either the session switch or the grant button. Keep hints inside the visible
area, out of the pointer’s way, and dismiss them when the target leaves view or loses hover.
Check that reading a hint never changes a setting or takes focus. See the
[contextual help review](../../backlog/done/contextual-help.md) for coverage. Use the same explanation
on the name, value and editor of a rule. Give each independent action its own consequence.
Keep the background opaque over dividers. Clicking, leaving, scrolling or switching pages
dismisses the explanation without moving keyboard focus.

## Records

Decision 228 (the window has no console page), decision 230 (CUO's own guard never blocks CUO's own surface),
and the [direct identity ticket](../../backlog/done/direct-identity.md) for host-local versus session
cheat-permission state.
The [settings review](../../backlog/done/online-ui-ergonomics.md) supersedes the earlier row styling:
"Only section headings receive a gray row fill." The 2026-12-19 UTC in-game readings there show that the
native list displays four of seven rows and its handle occupies four sevenths of the track.
Earlier records: [control art](../../backlog/done/online-ui-art-and-controls-overhaul.md) and
[panel blending](../../backlog/done/online-ui-panels-request-alpha-blend-false.md).

## Gaps

- The bilingual [live review](../../backlog/done/online-ui-ergonomics.md) pairs an English IP host with
  a Chinese guest. The seven-page pass checked visible editing and read-only controls in that pairing.
  It did not exercise every setting in both roles and languages.
