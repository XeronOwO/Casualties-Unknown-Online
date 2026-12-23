# Surfaces: the pages a player looks at

One page per player-facing surface. `../architecture/surfaces.md` is their index: each of its rows names the authority a
surface is judged against, its native counterpart and its accepted record. This directory expands those rows.

## The surfaces

| Surface | The page | Status |
|---|---|---|
| The console (command and chat) | `command-overlay.md` | page |
| The online window (lobby, members, network, administration) | `online-window.md` | page |
| The member menu (right-click a player) | `member-menu.md` | page |
| The quick panel (teammate actions) | `quick-panel.md` | page |
| The backpack panel (a teammate's pack) | `backpack-panel.md` | page |
| The medical panel (a patient's wound view) | `medical-panel.md` | page |
| Sleep status and roster | `sleep-hud.md` | page |
| Riding stop action | `riding-hud.md` | page |
| The status line (notices and refusals) | `status-line.md` | page |
| The world overlays (nameplates, network readout, pings) | `world-overlays.md` | page |
| Remote body presentation | `remote-body-presentation.md` | page |
| The drag cue (the use circle and its label) | `drag-cue.md` | page |

Every page above exists. A surface added later starts as a `GAP`: its first work item records the design before it changes behaviour.

## What every surface page states

The entry (which input opens it and what can still be used while it is open), the components it draws, the states it can
be in, the text keys it renders, what it must reproduce from the game's own surface, and its records.
