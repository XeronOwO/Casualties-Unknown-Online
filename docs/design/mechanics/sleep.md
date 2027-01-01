# Sleep, forced sleep and the sleeping body

Going to sleep, being forced to sleep by an effect, and what a sleeping body allows.

## What the player does

Sleeps in a bed or is put to sleep by an effect, and later wakes. In co-op the player also meets a SLEEPING teammate: a
body lying down, not conscious, that may need treatment or food.

## What the game itself does

Sleep is the game's own body state: the body lies down, its consciousness is suppressed, and the game's own wake rules
apply. Forced sleep (a mushroom tail and other mandatory effects) is the same state reached from an effect rather than a
bed, and the game treats it as ordinary sleep.

## Rules and states

- While riding, a player can start a nap only when the host enables `allowSleepWhileRiding`.
  This is off by default. The player must still meet the usual conditions on the wound panel,
  when using a sleeping bag and when resting with a trader. The bag check precedes wear
  (`Item.cs:6231-6235`). Trader rest sets the quality directly (`TraderScript.cs:505-513`)
  and counts as a voluntary choice. Active medication still prevents early waking.
  A rule change leaves sleep in progress alone. Forced sleep and rescue remain possible.

- A sleeping player cannot initiate an action. A teammate can still use an item on the sleeping body.
- Normal sleep and forced sleep share the game's sleeping body state, and treatment rules do not distinguish them. CUO does retain the source of an ordinary nap locally so the voluntary wake action cannot end effect-driven sleep.
- **Sleep quality affects energy recovery, on the game's four steps.** `Body.SleepQualityToRegen`
  (`Body.cs:1107-1122`) returns `0.7f` for a bad sleep, `0.85f` for a mediocre one, `1f` for okay and `1.25f` for a good one —
  so a CUO sleep rule that invents its own multiplier is a different game.
- The host sets `energyRecoveryRate` from `0.1` to `10.0` (default `1.0`). In `Body.HandleBody`
  it scales energy recovery while asleep or unconscious, including the native sleep-quality factor.
  Sleeping also moves a negative mood toward zero at the same multiplier. This extra step uses
  the game's mood normalization setting. Quality only affects energy. The separate once-per-second
  normalization, positive mood decay, medication, awake drain, stamina and world speed stay unchanged.
  Each owner's body and the host's remote vital simulation use the live rule once per native step.
  The game still decides when a nap ends.
- The room's `sleepAcceleration` rule controls automatic world speed. The default (`unconscious`) follows
  the native blackout condition. `Body` caps the sleep target at 10 and `PlayerCamera.HandleUnconsciousScreen`
  uses consciousness below 20 for both sleep and injury. The native camera also checks the fade and motion.
  CUO uses the body state for the room, independent of each camera.
- Every living in-world player must be below 20. `sleeping` additionally requires the body's sleep flag
  on every such player, including a nap caused by an effect. `never` prevents automatic acceleration.
  A camera change does not remove a living body from consideration. Dead players and members outside the
  world do not count. Missing state or no living players prevents acceleration.
- The host rechecks the group and the live rule each update. When eligible the clock runs at 25× (3.5× if
  anyone is dying) and clears the previous manual request. Losing eligibility returns that clock to 1×.
  Changing this rule does not change energy or mood recovery per unit of game time.
- Manual world-speed permission applies only to player input. The world-time request carries its origin so scripted last-stand and flash resets remain distinct from manual speed changes on both clients.
- A dedicated sleep HUD initially shows a compact sleeping count during play and expands to the living in-world roster only when requested; it does not require opening the Online UI. Players can collapse and reopen details without losing the compact controls. A sleep or in-world membership change returns the panel to the compact view. It yields to the CUO modal window/command console and the game's own keyboard or text input, then returns collapsed. Only a local, voluntary sleeper can receive the early-wake button, and only when the host's `allow_voluntary_wake` rule is enabled (default `false`). The compact HUD explains when waking is disabled or the sleep is forced. Sleeping-pill and effect-driven sleep do not expose the action and cannot be ended by it; the game's ordinary wake conditions remain in force. Players has no sleep actions. See [surface composition](../cross-cutting/surface-composition.md) and the [sleep HUD](../surfaces/sleep-hud.md).
- The [cross-player item rules](item-use.md) allow treatment, feeding and drinking on a sleeping target.
  Injury-related unconsciousness without sleep still prevents eating and drinking.
- **A nap needs more than being tired.** `Body.canTakeNap` (`Body.cs:34-40`) is
  "`energy < 35f && averagePain < 31f && sicknessAmount < 80f`" (or a component that grants it), so a body in pain or sickness
  cannot simply sleep it off.
- **Waking applies the night it ended on.** `WakeUp()` (`Body.cs:3360-3382`): a Mediocre sleep sets `badSleepAmount = 60f`, a
  Bad one `150f`, and a Good one raises `caffeinated` to at least `180f` and stamps `goodSleepTime` — the quality is not only a
  regeneration multiplier, it leaves a state behind.
- **A nap STRIPS the hands, and being unwell demotes it.** `Body.TakeANap` (`Body.cs:2764-2795`) toggles the wound view and
  calls `DropItem(0)`, `DropItem(1)` and `DropItem(2)` before sleeping — all three held slots are emptied — and it runs the ALT
  nap when "`sicknessAmount > 30f || totalHappiness < -50f || temperature < 34.5f || temperature > 38.5f`". Those two facts are
  the risk and the cost of sleeping, and a CUO sleep that keeps the items in hand has removed a game mechanic rather than
  avoided a bug.

## Refusals

| Condition | The player reads |
|---|---|
| the target is unconscious from injury, awake status is required and the body is not asleep | `refusal.patient_is_unconscious` |
| the target is dead | `refusal.patient_is_dead` |
| the operator itself is not conscious | `refusal.user_not_conscious` |

## Who judges

Sleep and waking are the sleeping player's own body facts: the client that owns the body writes them, and the host
arbitrates. A treatment applied to a sleeping body is executed by that body's client, which is awake enough to apply an
item even while the body sleeps.

## What travels

The host announces the rider option and the independent early-wake option together.
Until a member receives them, neither action is available on a teammate.

The body's sleeping and consciousness state, as part of the character data every client holds; a treatment's outcome as
the item's and the body's state.

## What the player sees and hears

A sleeping teammate is shown lying down and unresponsive; the medical view still lists their limbs, and a treatment
applied to them plays the game's own animation and sound on their body.

## Records

[Rider sleep](../../backlog/done/sleep-while-riding.md) covers nap eligibility, recovery and dismount.

[Cross-player use during sleep](../../backlog/done/use-on-sleeping-target-refused.md) records decision 270.
[Sleep controls](../../backlog/done/sleep-hud-access.md) covers the roster and voluntary wake action.
[Mood recovery](../../backlog/done/sleep-mood-recovery.md) records both recovery terms and the live measurements.

## Gaps

The full set of native wake conditions, including the effect of treatment, is not recorded here yet.
