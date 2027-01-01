# Watching a teammate

A player who cannot act can watch the run and return to their own body without
changing its condition. The host decides how much of the world an observer
can see. Each client moves only its own camera.

## What the player does

- When asleep or unconscious, use **Watch teammate** on the spectator HUD near the
  bottom of the screen. A death or ending screen that already offers Watch owns
  the entry until it closes. Tear off the printed receipt as usual. Only its return
  action offers Watch. The spectator HUD then controls the follow camera.
  Following starts immediately, without a cheat grant or a right-click on another
  player. A healthy player still in play cannot use these controls without an override.
- Sleep and voluntary waking remain available under the usual rules. Watching
  cannot turn a forced sleep into a voluntary nap. The followed player keeps
  full control of their own body and receives start and stop notices.
- Size the observation bar to the localized buttons. Wrap only when they exceed the available canvas.
- Use **Previous** or **Next** on the spectator HUD when another living teammate is available.
  **Return** restores the local
  view, including a death screen or personal ending if present. Recovery,
  revival and loss of the target end ordinary observation. A remaining
  teammate can be selected again. No free view opens automatically.
- The watched player must be alive, present in the same world, and still
  playing. A selector must name a single teammate. No controls can move the
  watched player or operate their inventory through the camera.

The follow camera centers on the watched player until the visible area
reaches an edge of the current layer. Near an edge the player can move
away from the center of the screen. The limits follow the local zoom
and aspect ratio. Free view and the return to the local body use native
camera positioning. The radiation front stays in the world and becomes
visible when it reaches the view.

## What the game itself does

The native death sequence opens the end screen. The camera normally follows
its own body. In free camera the game reads the arrow keys, moves the view
and clamps it to the world. CUO leaves the camera's body unchanged and
chooses which position, HUD and effects to display.

## Rules and states

The three Admin rules travel in the host announcement and in named rule
templates. A joining client waits for the announcement before offering
ordinary observation. A new announcement applies to an existing view.

| Host rule | Default | Result |
|---|---|---|
| `allowSpectating` | on | Allow ordinary observation. Switching off ends it immediately. |
| `allowSpectatorFreeCamera` | off | Let observers leave the followed position. Revoking permission restores the follow camera. |
| `spectatorMirrorEffects` | on | Include the target’s screen effects and critical sounds while following. Switching off leaves the status strip and ordinary world sounds available. |

**Free camera** or the configured key (F7 by default) switches views while
watching. The arrow keys move the free camera. Hold Shift to move faster.
Free view clears the teammate's blackout, screen shaders, critical audio,
limb display and vitals strip. **Follow again** returns to that teammate.

`/gamemode spectator` needs cheat permission and takes priority over ordinary
entry and free camera limits, even when invoked during an ordinary watch.
It survives recovery until `/gamemode survivor` or leaving the run.
The shared effects rule still applies to following. Free view is always clean.
`/spectate` selects a teammate subject to the same policy as the HUD.
`/spectate off` ends following without canceling an explicit mode.
The original `/freecam` toggle follows the same rules while watching. Outside
a watch, an independent camera needs cheat permission. Both local camera
commands wait for the grant and rule announcements before allowing an override.

## Personal endings

A player can also finish a personal route while their body is still alive.
On the surface, reading the mercenary paper counts toward the shared
descent. Its menu button stays disabled until the change of layer settles.
At the lab the paper offers Watch when the rules allow it and another participant has a body
that the local camera can follow. A player who has left play cannot be selected.
If everyone has finished, the paper retains its native return to the menu.
The normal pause menu is never a request to follow a teammate.

Stop or loss of the target returns the reader to their existing paper.
After Continue or a reconnect directly to the lab there is no paper to
restore. When allowed, the camera follows an available teammate once, without replaying
the ending. Stop leaves a hint about Watch teammate and the pause-menu key (Esc).
The hint yields to the Online window
and disappears while following. An observer waiting alone can still leave
through the pause menu. Neither their local equipment nor a peer's copy of
their body may reappear when the character and world checkpoints arrive.

## Leaving a run while the room stays open

A player who returns to the menu after a death, a personal ending or a
spectator command must be able to play the next run with their own HUD,
camera and sound. Stopping the follow inside the current run still returns
to the death screen or the paper. A player who entered observation with
a living body may keep observing while that run continues.

The client releases the watched target, camera, HUD, receipt controls and
sound restrictions when it reports a real return to the menu. The room
can stay connected across that transition. Following the host into a new
layer remains part of the run. A restored Merc observer in the laboratory
uses the returning-observer flow above.

Check the menu before disconnecting and the next run with the same clients.
The ending must leave neither a watched player nor a spectator sound gate.
A pad launch and a block placement must play on both sides. The ordinary
Watch, Stop, revive and lab rejoin cases still apply.

## Refusals

| Condition | The player reads |
|---|---|
| the selector names more than one player | the line names how many matched and asks for one |
| the named member cannot be watched | the line names why (condition, host rules, or target availability) |

## Who judges

The spectator's own client decides what it renders; the followed body's state is the owner's, projected to the spectator.
No rule about the world is evaluated by a spectator.

## What travels

The host announces visibility limits. Each change of target sends a notice. Existing player updates supply the followed body’s state.

## What the player sees and hears

The followed player's view, with the game's own spectator presentation; the spectator hears what that position hears.

## Records

See the [console surface](../../architecture/surfaces.md), decision 184 and
the [original spectator behavior](../../backlog/done/dead-player-spectating.md).
The December playtest changed ordinary access, free movement and effect policy.

## Gaps

The host controls what a standard client offers. All clients still receive
player state for normal rendering. These controls do not filter replication.
