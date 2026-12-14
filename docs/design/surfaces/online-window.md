# Online window: the session's own panel

The window that shows who is in the session and lets the player reach the session surfaces.

## What the player does

Opens the session window, reads who is in the session, and moves between its pages: the lobby (who is here, join or leave),
the network (the connection's own state), the administration page (the host rules a player may read) and the world pages.
The player expects the window to show the session as it is, and the controls it offers to be the ones that apply right now.

## What it is

A CUO panel drawn on the game's canvas, built from one action table per frame, with one page visible at a time. Its pages
are the session's own facts, not the world's.

**The pages are a closed list, six of them.** `Plugin/OnlineUiPage.cs` declares `Home`, `Players`, `Network`, `Admin`, `Worlds`
("the world library: the worlds on disk, their backups, and the restore (decision 198)") and `Preferences` — so a page that is
not one of those six is a different surface, not a new tab.

## Rules and states

- **When the adapter's install refuses, the window's Home page says what this game update broke, in the reader's
  language.** The refusal publishes the failing REQUIRED capabilities by id (`PatchInstallLifecycle.RefusedCapabilityIds` →
  `IGameAdapter.RefusedCapabilityIds` → `IAdapterCapabilityQuery`); the window owns the wording, turning each id into the
  `capability.<id>.title` key through `Runtime/OnlineUi/OnlineUiCapabilityTitles.cs`, and renders `home.adapter_refused` in
  red above the Steam block: "CUO cannot start multiplayer: this game update broke {0}. Everything else in the game still
  runs." A hook no capability claims reads as the unclassified-system line rather than vanishing, an OPTIONAL capability's
  failure degrades alone and never shows the line, and a healthy install answers an empty list. The normal installer reads
  real verification failures, not the old `CUO_FAULT_CAPABILITY` acceptance switch. Measured 2026-11-18 with the then-existing
  test switch: the first build interpolated the catalog's English titles, so the Chinese line
  carried "Medical treatment, wounds and the remote medical view" verbatim; the ids-and-keys split is the fix.
- The window has no page for the console: the command surface is its own overlay, and the window does not duplicate it.
- **A setting reads across its full row.** The window, quick panel and player menu keep the game's frame, type,
  checkbox and dropdown arrow. Sections and settings sit on distinct neutral grey bands; text-only hints, spacing
  and rows of buttons have no extra box. A paired slider's name and value use the same shade. The band takes no
  clicks. `OnlineUiWindowLayout.RowShade` chooses the shade; `OnlineUiWindowRowView.ApplyBand` draws it behind
  the row. The fill cannot be a tinted copy of the border: the [sprite reading](../../backlog/done/online-ui-art-and-controls-overhaul.md)
  found that the body of `uiBlockNano` is "opaque BLACK".
- The first frame of a different tab starts at its top. The shared scroll view keeps its position while the same
  page updates; `OnlineUiWindowView.ApplyTabs` stops motion only when the selected tab id changes.
- **Admin shows four permanent groups:** access and permissions, player interactions, run and layer settings,
  death and respawn. Each header counts changed settings among the rows the reader can see. The comparison is
  against a fresh install, never the previous lobby, the reader's local configuration or the fallback for a
  malformed value. `Runtime/OnlineUi/OnlineUiHostRules.cs` uses `HostRuleSet.FromOptions(new HostRulesOptions(), new RespawnOptions())`
  and compares numbers before rounding. If rounding would hide a difference, both views display the exact
  value instead. Grouping does not reorder command completion.
- The active host sees **Reset** only beside a changed rule. It writes that rule alone through the same
  `HostRulesConfigEditor.TrySet` as an edit. For a numeric setting the button occupies a slot next to the
  name. `OnlineUiRowModel.WithSettingAction` keeps the slider and field at stable indices when the button
  appears, because `OnlineUiViewSource.Sync` rebuilds a slot whose control identity changes. Members see the
  announced value and, when different, its default on a read-only grey band. Until the first announcement
  `Plugin/OnlineUiAdminDrawer.cs` reads `ctx.AnnouncedRules.Current` and shows `admin.waiting` if absent.
  PvP and auto-continue are marked inactive: `Runtime/Configuration/HostRulesOptions.cs` calls them reserved.
- A page shows the facts it owns and offers the controls that apply to them; a control whose action does not apply is not
  offered rather than offered and refused.
- The window's pointer handling never blocks the game's own input outside its own rect, and its own controls are reachable
  while the world is being played.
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
- **A page that overflows has a scroll affordance whose arithmetic is the design's.** `OnlineUiPageScroll.cs` decides "whether
  a page needs one at all, how much of the track its handle fills, where the handle stands … and what position a click on the
  track asks for" — the answer to the user's report that a page "has a part that goes p[ast what is] shown, and I don't see
  [a scrollbar] on the right".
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

## Records

Decision 228 (the window has no console page), decision 230 (CUO's own guard never blocks CUO's own surface). Accepted:
`../../backlog/done/online-ui-art-and-controls-overhaul.md`, `done/online-ui-panels-request-alpha-blend-false.md`.

## Gaps

- Visual checks of row contrast, Chinese/English text wrapping and native pointer targets require the running game.
