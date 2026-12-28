# Verify multiplayer challenges and show teammates' pursuers

- Status: Todo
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

## Acceptance

- Check every native challenge individually and in combination on both roles. Include new characters
  joining below the starting layer, respawn, layer transition, reconnect and Continue. Avoid reapplying
  starting penalties to restored progress. Correct gaps in character initialization and replication.
- Verify independent pursuit, hiding and pauses, both injury branches, host acceptance of the victim's
  state and persistence. Check observers for duplicate consequences and unrelated victims.
- Compare local and translucent remote pursuers together, at distance and when overlapping. Check
  multiple players, late entry, disconnect, world changes, disabled challenges and ordinary Observer behavior.
  Record per-client state, build identity and visual evidence limits.
