# Sleep HUD: compact coordination during play

## What the player does

While moving or treating a teammate, the player can notice how many living in-world members are asleep. They can open the full sleeping/awake roster when coordination needs names. A local voluntary sleeper can wake when the host allows it.

## What it is

A local, non-modal status surface on the game's canvas. Its first content row shows the current sleep count, with `Details` and any permitted local wake action on a separate control row. `Details` opens the roster and `Collapse` returns to the compact count. The Players page remains read-only and does not host sleep controls.

## Parts and states

- It appears only during an active session, while the local player is in the world and at least one living in-world player sleeps.
- The compact count is the first visible content row and shows the sleeping count and total roster size without sharing its text box with buttons. The next row keeps `Details` and any permitted wake action available for as long as the count is relevant. There is no close button. A sleep or roster change returns the panel to the compact view.
- The expanded view starts with a visible roster heading, names sleeping and awake members, offers the local voluntary wake action when permitted, and offers `Collapse` to return to the count.
- When local waking is disabled or the local sleep is effect-driven, the compact view keeps the reason visible and the expanded view gives the full roster context.
- CUO's modal window or command console and the game's own keyboard/text input temporarily hide the HUD. When play resumes, the roster is collapsed. A session with no sleepers removes the HUD and resets the roster.
- It takes no keyboard focus. Its controls use text labels and respond only inside the panel's own bounds.

## Refusals

| Condition | The player reads |
|---|---|
| The host disabled voluntary waking | `sleep.wake_refused_host` |
| Sleep came from a forced effect | `sleep.wake_refused_forced` |
| Voluntary waking is available | `sleep.wake_button` |

## Who judges

The local player client builds the roster and decides whether to show the local action. The existing wake service guards the action against current sleep source and host rules. The panel does not decide or replicate wake state.

## What travels

Sleep and in-world membership use the existing player-state paths. The expanded/collapsed choice stays local and is not replicated.

## What the player sees and hears

The default is a compact top-centred panel. Its first content row shows the count. The controls below the count let the player inspect the roster or wake when permitted. Players can collapse and reopen the same roster repeatedly without waiting for a change or opening another menu.

## Records

- [Continuous access during sleep](../../backlog/done/sleep-hud-access.md) supersedes the former dismissal behavior.
- [Sleep and forced sleep](../mechanics/sleep.md)
- [Surface composition rules](../cross-cutting/surface-composition.md)
- [Player recovery and waking](../../backlog/done/player-stamina-recovery-and-sleep-wake.md)
- [Player-page information boundary](../../backlog/done/player-page-information-only.md)

## Gaps

The paired check covers the ordinary two-player view. Long names, other UI scales and native dialogs beyond text input need separate evidence before making broader layout claims.
