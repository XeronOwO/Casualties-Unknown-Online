# Verify multiplayer challenges and show teammates' pursuers

- Status: In progress
- Priority: High
- Category: Run settings and player state
- Related: [native settings](../done/1.0-run-settings-extended.md), [extra challenges](../done/retail-difficulty-options.md)

## Player outcome

Each participant experiences the host's chosen native challenges on their own character. A pursuer
can catch only its target. Show other players' pursuers at lower opacity so their positions are
recognizable without obscuring the local threat. A remote image cannot cause damage, camera effects,
sound, collisions or interactions. Preserve the native appearance and behavior of the local threat.

## Design

`docs/design/game/ui-and-settings.md` describes the run settings and extra challenges.
Keep the game's own challenge choices there. The local character experiences each effect
and the host records the resulting body state. Remote pursuit is visual only.

## Scope and initial findings

On the installed assembly with SHA-256 prefix `5F6C7BB747CD`, `RunSettings.cs:206-214` lists permanent
addiction, mind wipe, zero skills, blindness, peg limbs and the immortal snail. These are distinct from
CUO's additional difficulty settings. The run settings reach guests and saves through the generic
dictionary. `WorldGeneration.cs:258-302` initializes the first five only at starting depth.
`Observer.cs:39-108` pursues the local camera's body and directly changes its consciousness and limbs.
No remote pursuer representation was found. Replicating settings alone cannot establish damage parity.

## Run sheet

- [ ] A fresh host or guest, including a late entrant, starts with the selected penalties once.
  A returning character keeps earned skills, treatment and gear. Check replacement bodies separately.
- [ ] The local pursuer remains the visible threat even on top of another one. Teammates can see
  a dimmer pursuer, and crossing its path has no effect. Look for stale images after leaving or changing layer.
- [ ] Confirm that a catch changes only the victim and reaches the host and observers. Check saved
  injuries on return. Keep the ordinary distant observer unchanged in runs without the challenge.

## Implementation

The entry hook now uses the presence of a queued character to guard the five native grants
together. Local restores include the facial injury timer. Both revive paths keep the character's
prostheses and long-term medical effects. The remote snail uses one optional world position
in the existing player stream. The target's game remains the sole source of contact. Viewers
draw a sprite at 42 percent opacity behind their own and discard stale positions after one second.

## Acceptance

- Check every native challenge individually and in combination on both roles. Include new characters
  joining below the starting layer, respawn, layer transition, reconnect and Continue. Avoid reapplying
  starting penalties to restored progress. Correct gaps in character initialization and replication.
- Verify independent pursuit, hiding and pauses, both injury branches, host acceptance of the victim's
  state and persistence. Check observers for duplicate consequences and unrelated victims.
- Compare local and translucent remote pursuers together, at distance and when overlapping. Check
  multiple players, late entry, disconnect, world changes, disabled challenges and ordinary Observer behavior.
  Record per-client state, build identity and visual evidence limits.
