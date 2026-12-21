# Heal and reset: putting a player's body back

The console's cheat verb that resets a player's state — health, limbs, moodles — and what it does in co-op.

## What the player does

Types `/heal` to reset their own body, or adds a selector (`@s`, `@p`, `@a`, a name) to target one or more players.
The affected bodies come back whole: lost health restored, severed limbs regrown, the hollow state cleared, and death
ended in place rather than by respawning the party.

## What the game itself does

The game's own `heal` command resets a body but "does not restore severed limbs", so the console verb's native half is the game's reset plus a restore this project adds. The hollow clear runs the native heal path so nothing of the hollow presentation survives.

## Rules and states

- **Revive happens IN PLACE.** The user's ruling when the verb landed: revive "in place", the trader-revive reading, not
  the next-level respawn's.
- **An omitted selector means the requester.** This matches the game's local `heal` command and keeps `/heal` usable
  without learning selector syntax; `/heal @s` is equivalent, and another player still requires an explicit selector.
- **The host computes the continuous state; the affected client judges each event and applies the host's rows to its own
  body.** That direction is the user's ruling for the health family, and `/heal` follows it: a reset the host decides
  reaches the client that owns the body, which applies it and reports what it applied.
- **A reset must be able to reach the host-owned vitals.** The defect the record closes is that a `/heal` reset "cannot
  restore the host-owned vitals"; the fix is that the same reset path covers them, not a second path.
- **Skills modify CURVES, so a reset that restores the numbers alone is not a reset.** `Body.cs:25-107`: `actualStaminaStrength`
  is `staminaStrength.Evaluate(stamina * 0.01f)`, the legs' strength sums that curve per leg, and the workout animation reads
  `1f + skills.STRFrom10 * 0.07f` — a skill is an input to a curve the game evaluates every frame, which is why the kit's
  effects follow the character's own skill state rather than a flat bonus.
- **The game's own resuscitation is a roll with a floor, and it is spent once.** `TryLastStand` is offered only while
  `brainHealth <= 15f`, sets `triedRollingLastStand` whether it succeeds or fails, and a success writes the whole body's vitals
  (see `cpr-and-revival.md`); the run setting `infinitelaststand` is what makes it repeatable. So "bring a body back" is either
  that one roll or a CUO path with its own recorded reason — there is no third mechanism to inherit.
- **A skill is a LEVEL plus an experience curve, and levelling can cross several levels in one gain.**
  `Skills.cs:17-70`: `STRFrom10` is `STR - 10f`, and a level's bounds are `GetExperienceForLevel(STR)` /
  `GetExperienceForLevel(STR + 1)`; `GetExperienceForLevel` (`:134-165`) is piecewise — `60` per level below ten, `100` at ten,
  then `* 1.18f` each level with a steeper term above twenty. `AddExp` (`:78-140`) scales the gain by `Skills.xpGainMult` and
  runs "`while (xp >= xpToLevel) { level++; UpdateExpBoundaries(); }`", so one award can raise a stat twice — and each level
  announces itself with the `skillup` key (stat name + new level) and the `music/levelup` sound. A reset that sets a level
  without moving the experience bounds inside the level leaves the character's next gain wrong.
- **Severed limbs are restored by CUO, because the game has no path for it.** The ticket states the reason: "the game's
  own `heal` command does not restore severed limbs". The restored limb survives a save cut, a continue-run restore and a
  process restart, because the limb is a persisted body fact.
- **The hollow state is cleared through the native heal path.** Clearing it removes the `MindwipeScript` component and its
  canvas overlay, so nothing of the hollow presentation is left behind.
- A reset reports what it applied, and the applied result is what the body holds afterwards: an applied result naming a
  value the reset table does not write is refused whole.

## Refusals

| Condition | The player reads |
|---|---|
| the selector matches nobody | the line names the selector |
| the request names several bodies where one is required | the line names the count |
| the applied result contradicts the reset table | the result is refused and the snapshot stays |

## Who judges

The host computes the reset and the continuous state; the body's owner applies it to its own body and reports the applied
result, which the host stores through the authority path. A member may run the verb only with the cheat grant (see
`../cross-cutting/permissions-and-commands.md`).

## What travels

The selector's expansion, the reset the host decides, and the applied result the owner reports back.

## What the player sees and hears

The body comes back: health and limbs restored, the hollow overlay gone, the revived player standing where they fell.

## Records

Decision 184 (the affected side judges). Accepted: `../../backlog/done/heal-cheat-command-state-reset.md` (all six rows),
`done/heal-command-limb-and-hollow-restore.md`, `done/heal-restores-severed-limbs.md` ("the game's own `heal` command does
not restore severed limbs"; the restored limb survived a `/save` cut, a continue-run restore and a process restart),
`done/heal-reset-does-not-restore-host-owned-vitals.md`, and `done/health-simulation-and-host-authority.md` for the
direction quoted above.

## Gaps

- The reset table's exact fields and their clamps are held by the implementation and its acceptance records rather than
  stated here yet.
- What a reset does to a body that is being carried is not recorded here yet.
