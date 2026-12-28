# Verify multiplayer challenges and show teammates' pursuers

- Status: Done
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

- [x] A fresh host or guest, including a late entrant, starts with the selected penalties once.
  A returning character keeps earned skills, treatment and gear. Check replacement bodies separately.
- [x] The local pursuer remains the visible threat even on top of another one. Teammates can see
  a dimmer pursuer, and crossing its path has no effect. Look for stale images after leaving or changing layer.
- [x] Confirm that a catch changes only the victim and reaches the host and observers. Check saved
  injuries on return. Keep the ordinary distant observer unchanged in runs without the challenge.

## Implementation

The entry hook now uses the presence of a queued character to guard the five native grants
together. Local restores include the facial injury timer. Both revive paths keep the character's
prostheses and long-term medical effects. The remote snail uses one optional world position
in the existing player stream. The target's game remains the sole source of contact. Viewers
draw a sprite at 25 percent opacity behind their own and discard stale positions after one second.

A reconnect during the disconnect grace period now keeps the member but retires
the old player stream. On re-entry the host issues a new entity ID and sends the
roster again. Other peers see the departure and replacement without a second
membership event.

## Direct checks on 2026-12-28

Two isolated IP Direct clients ran the Pinyin Acceptance build
`0.1.0+1ee4998389eb42c42580024b66bf7cab00c3cb62`.

- `native-challenges` passed in 191.8 s. Start a new world for each of the first five
  switches in isolation. Both peers got exactly one permanent addiction and one dose,
  an active mind wipe, zero skills, both eyes gone or four peg limbs respectively.
  Neither peer started pursuit or drew a remote image in these runs. The host logged
  14 warnings and the guest 10, with no errors. Warnings included transient item
  custody differences, sample content, a missing report at a save cut and disconnects
  between worlds.
- `native-pursuit` failed on quick reconnect. The guest kept the missing limbs but
  had no host entity for the incoming position stream. Retaining the presence had
  suppressed the new activation. The menu and in-world reconnect tests both failed
  against the old handler. Keep the quick path in the live check.
- `native-challenge-return` failed its original inventory check. The guest lost
  consciousness and dropped the starting dose. Both sides placed it in the world.
  The restored guest retained strength 2, four pegs and the severe wounds. The
  corrected check counts supplies in the world and in hand across the save.

On Pinyin Acceptance `0.1.0+2d1125d2def2d0a6315fdbe5f99f0cb68e1bd6e7`, the same pair of roles
ran `native-pursuit` in 63.7 s. Each side had three warnings and no errors. The guest lost
two limb segments, disappeared from the host's view, rejoined with both losses and saw the
host's pursuer. The host's later catch cost one segment and left the guest's count unchanged.
The guest view showed the fainter sprite to the left. The host capture still showed the
prior distant position, so the capture now waits for the other side's horizontal offset.
Warnings included example content, item custody and blood model drift.

The combined return on that build passed the character and supply checks, including two
loose doses and one held across Continue. It failed the log check in 101.5 s with two host
errors. The only refused row was an opened shuttle. The native controller removes itself
after ten seconds. An expired saved animation with no remaining controller now counts as
complete. Live, early, invalid and misplaced cases retain the missing-target failure.
There were 521 host and 516 guest warnings, chiefly Unity sprite tiling on both sides.

### Corrected checks

Pinyin Acceptance `0.1.0+e42b9e21b4b8e0ea4a215939756f1623e65b054f` matched all 62
installed files. Both isolated IP Direct clients verified 376 patch targets. Steam did
not initialize in the isolated guest. No Steam lobby or public-network claim follows.

- `native-pursuit` passed in 58.6 s. Both views showed the native sprite in front,
  with the remote image at one quarter of its alpha. At 1280 × 770 the host saw the
  bright threat on the left, the guest on the right. Separation was 11.38 and 11.41
  world units. At 0.11 and 0.26 units the native silhouette remained in front.
  Neither view gained an interactive component. The real Observer paused for an
  unconscious target and hid during forced movement. The host recorded three lost
  segments on the guest and none locally. The remote image disappeared on exit,
  returned on both clients and the guest kept all three losses. A second catch
  removed two host segments without altering the guest. Three warnings per role
  concerned example content, item custody or blood estimates. No in-case errors.
- `native-challenge-return` passed in 87.5 s. With all six switches, the host
  carried strength 2 through descent. The new guest started at strength 0 on
  layer 1 with four pegs, blindness, addiction, a dose and an active mind wipe.
  After advancing to 2, the guest took the other catch branch. The host recorded
  head and torso injury only for the guest. Continue retained both players'
  strength, the guest's injury and one loose and one carried dose. No duplicate
  grant. Of 520 host and 516 guest warnings, 512 on each side were Unity tiling
  messages. Others included content, custody and connection changes. No in-case
  errors. This seed had no saved door opening.
- On a separate isolated host, Continue from a copy of the failing cut above.
  The door event was 904.3 seconds old. The live world took the one opening
  and refused zero rows, with 269 loose items restored. The load from the archive
  to the live world took 10.1 s. There were 258 warnings (tiling and example
  content) and zero errors. No personal save was opened.

The Release build at the stream fix passed 8,518 functional tests and 949 gates.
The subsequent door change passed 321 focused tests and formatting. The third
participant's stream, replay expiry and two revive paths were exercised in code
(`StateStreamTests`, `HandshakeTests`, `ReviveKeepsTheSameCharactersChallengeProgress`).
Those checks cover preserved eye treatment, peg identity, skills and addiction.
Live play used two clients. A remote sprite has only its transform and renderer,
so crossing it cannot execute the local Observer's contact code. The comparison
covers the inspected views, without a claim about every background or display.
All 25 protected configuration files retained their original bytes and timestamps.

## Acceptance

- Check every native challenge individually and in combination on both roles. Include new characters
  joining below the starting layer, respawn, layer transition, reconnect and Continue. Avoid reapplying
  starting penalties to restored progress. Correct gaps in character initialization and replication.
- Verify independent pursuit, hiding and pauses, both injury branches, host acceptance of the victim's
  state and persistence. Check observers for duplicate consequences and unrelated victims.
- Compare local and translucent remote pursuers together, at distance and when overlapping. Check
  multiple players, late entry, disconnect, world changes, disabled challenges and ordinary Observer behavior.
  Record per-client state, build identity and visual evidence limits.
