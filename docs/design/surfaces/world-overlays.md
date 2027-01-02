# World overlays: what is drawn in the world

Nameplates, the network readout, off-screen arrows and transient location pings.

## What the player does

Looks at a teammate and reads their name above them; glances at the readout for the connection's state; follows an arrow to
an off-screen teammate; sees a ping where something happened.

## What it is

Labels and markers drawn on the game's canvas at world positions, belonging to players and events rather than to a panel.

## Rules and states

- An overlay carries no input: it never eats a click the game or a panel needs.
- An overlay is a projection: it is drawn from state the client already holds and asserts nothing of its own.
- A nameplate follows its player above the head, including when dead or carried.
  Its font, head clearance and edge padding stay consistent as the player moves.
- A full-screen story replaces world labels, arrows, pings and readouts on that
  screen. Ordinary dialogue and a teammate's independent play keep their cues.
  When the last click finishes a shared story, leave its closing page or
  personal result in place until the next screen takes over. Show the count
  of finished readers at the lower right. Hover there for the remaining names
  and use the wheel for longer lists. The host counts only living participants
  on the relevant routes. A separate ending never holds up the escape group.
- The readout describes the current connection. It excludes machine details.
- An off-screen arrow points toward its subject. Its label stays inside the screen
  margin on all four sides and at the corners.
- Middle-click a free world point to show a temporary pixel marker. Four separated
  corners frame the position. A chevron points into the clear center. A second
  click within 400 ms moves the marker and replaces the chevron with an upright
  warning. The sender's name stays outside the frame. If a nearby player's
  name covers the symbol or its caption, move that name up just far enough
  to clear the ping. Near the top, use the nearest free side if necessary.
  Keep the world point fixed as the camera moves. The arrow at a screen edge
  still follows the bearing. Both peers fade the mark in its final second and
  remove it after five seconds. See [location pings](../../backlog/done/pixel-art-location-pings.md).
- The launcher in the screen corner fades while idle to keep the play area visible.

## Refusals

None: an overlay that cannot be drawn is a defect of its own surface, not a refused action.

## Who judges

The client that draws the overlay, from its own projection. The host decides nothing about an overlay.

## What travels

The player names, positions and session facts the overlays are drawn from — all of them already carried for other
purposes.

## What the player sees and hears

Names above bodies, a small readout, arrows at the screen's edge for teammates outside the view, and short-lived pings.

## Records

Decision 232 (the world-space overlays are labels on the network/hud family rather than a new surface). Accepted:
`../../backlog/done/ragdoll-state-not-visible-to-remote.md`, `done/high-sleepiness-squint-not-visible-remotely.md` (both
about a body's state reaching the remote view).

## Gaps

- Which overlays exist today, and which are still missing for a remote body, is not enumerated here yet.
