# Spectator: following the party after dying

Watching another player's body after your own has died.

## What the player does

Dies, sees the death screen, and either watches the run from above or possesses a teammate to see through their eyes. The
player expects to see through that member's eyes, to control the mode with the keys the reference co-op mod uses, to stop
and return to the death screen, and to come back to their own body when revived.

## What it is

Two modes on one death screen: PURE OBSERVATION (a free camera over the run) and POSSESSION (the camera inside a
teammate's body, with that body's screen effects and sounds). The accepted record says the pivot landed "mode and its two
entrances, pure observation, possession, the KrokMP-aligned controls, the mirrored screen effects and sounds, the native
status icons presenting the watched body", and that the superseded host rules were removed end to end
(`done/spectator-superseded-host-rules.md`). The user's request behind it, in their own words, was to be able to watch
others and to see through them after the controlled character dies.

## What the game itself does

The game's own spectator mode attaches the camera to another body. In co-op the followed body is a teammate's, whose state
the spectator's client already holds as a projection; possession shows that body's own presentation rather than a copy.

## Rules and states

- Following is one camera on one body: a request naming several players is refused rather than resolved to the first
  match.
- A spectator judges nothing about the followed body: it sees the state the owner's client produces, and its own actions
  do not reach that body.
- Stopping returns the player to the death screen; a revive returns them to their own body.
- A member who leaves the world while being followed cannot be followed any more; the spectator returns to the death
  screen.

## Personal endings

A player can also finish a personal route while their body is still alive.
On the surface, reading the mercenary paper counts toward the shared
descent. Its menu button stays disabled until the change of layer settles.
At the lab the paper offers Watch only when another participant has a body
that the local camera can follow. A player who has left play cannot be
selected from the paper, Quick Actions or the camera switcher. If everyone
has finished, the paper retains its native return to the menu. The normal
pause menu is never a request to follow a teammate.

Stop or loss of the target returns the reader to their existing paper.
After Continue or a reconnect directly to the lab there is no paper to
restore. The camera follows an available teammate once, without replaying
the ending. Stop leaves a hint with the configured Quick Actions key
(default F6) and the pause-menu key (Esc). The hint yields to Quick Actions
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
| the named member cannot be watched | the line names why (not in spectator mode, or their body is not present here) |

## Who judges

The spectator's own client decides what it renders; the followed body's state is the owner's, projected to the spectator.
No rule about the world is evaluated by a spectator.

## What travels

The choice of whom to follow, and the followed body's state as it already travels to every client.

## What the player sees and hears

The followed player's view, with the game's own spectator presentation; the spectator hears what that position hears.

## Records

`../../architecture/surfaces.md` (console row for the `/spectate` verb), decision 184 (a spectator judges nothing). Accepted: `../../backlog/done/dead-player-spectating.md` — the 2026-10-24 pivot, quoted above — and `done/spectator-superseded-host-rules.md` for the cleanup it created.

## Gaps

- The exact key that stops following, and what happens when the followed body dies while being followed, is not recorded
  here yet.
