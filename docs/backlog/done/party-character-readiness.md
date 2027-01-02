# Party readiness

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 53

## Design

Wait for character confirmation before the party starts loading.

The host can start a group selection and cancel it while waiting. A
guest can choose in advance or respond to that invitation. The button
keeps its action and a live count visible without changing the layout.
Hover over the same button on either side to see who still needs to
confirm. Keep the list current while the pointer is still, distinguish
players with the same name and show a clear all-ready state. Opening a
list must never require confirming a choice or leaving the picker.

See [`docs/design/model/session-lifecycle.md`](../../design/model/session-lifecycle.md).

## Run sheet

A guest who had not chosen a character could back out of the picker
opened by a host start. The host saw two Experiment portraits, waited
through the 30-second world entry timeout and entered alone. The guest
could choose later from the main menu and join the running world.

- [x] Keep ordinary voluntary selection dismissible. For a host-initiated
  choice, disable Back and cover equivalent cancel inputs. Restore a safe
  exit when the start is cancelled or the room ends.
- [x] Show the number of confirmed choices and the current party size on
  the ready button, for example `1/2`. Count each participant once.
  Update the count for changes of choice, joins, disconnections and retries.
- [x] Hover on the start and ready buttons before and during a group
  selection. Check missing names, long names, a larger party, changing
  membership and the transition to all ready in both languages.
- [x] Wait for all participating players to confirm before starting the
  shared load. Exercise a selection lasting longer than 30 seconds. The
  world-entry timeout must not turn someone still choosing into a late join.
  Preserve recovery from a genuinely interrupted load and normal late joins.
- [x] Check both loading views against the actual participants and their
  confirmed characters. An unknown choice must not look like a confirmed
  Experiment. Cover preselected, mixed and initially unselected groups,
  including more than two players and multiple rows.

## Layout and cause

Seats fill each row from left to right. The right half faces left, with
the middle seat in an odd row facing right. Further rows sit above the
first. Four people occupy three seats plus one in the opening pod and
a single row on open ground. The old loading view substituted
the first sprite for a missing choice. A guest's confirmation stayed
local until the body arrived. The host had already sent the world
invitation and armed the load timeout.

## Resolution

A new game has a menu phase owned by the host. The host counts as ready
after pressing Start. Confirming earlier lets a guest leave the picker
and follow automatically. Switching portraits revokes the previous
confirmation. The host can cancel from the same button or return to the
settings without erasing guest choices. Each member can change only
their own choice in this menu. Joins and departures change the total.
The host freezes the agreed seats before sending the world invitation.
The first loading screen uses those choices until character facts arrive.
An unknown remote seat stays empty. The existing recovery timeout still
applies once world loading has begun.

## Verification · 2027-01-02

Release Acceptance over direct IP in isolated game installations, based
on `707c03b77` with these changes. Each installation matched 61 plugin
files and installed 402 patch targets. SHA-256 prefixes for the gameplay
checks were `C5F794DF398A` (plugin), `AB4F5635C26C` (adapter) and
`BD8D1593B8E3` (runtime). The final tooltip-only pass matched
`397F83135E8D`, `92B756BEDB36` and `BD8D1593B8E3` on both clients.

- `character-choice` passed. The guest could back out of ordinary Play.
  During a host request, Back was disabled and the host stayed outside
  the load gate for 31 seconds. Cancelling restored Back and changed
  the tooltip under a stationary cursor. Starting again gave both sides
  the same two visible, noninteractive seats in character order 1, 0.
  A second start required fresh choices. Solo unlocks were unchanged.
- In a three-client start, an arrival changed the display from 1/2 to
  1/3. Confirmation, a changed portrait, cancellation and departure
  updated both totals and names. Escape could not close the required
  choice. The host and two guests each saw the other two character types.
  A guest who confirmed and closed Play entered with the chosen character.
- `two-member-loading-party` passed. A late entrant saw three seats.
  All three clients kept three on descent. The next solo descent restored
  the native image. `new-member-continue` passed with one deliberately
  missed invitation and one recovery request. The suite now waits for
  the host's actual in-world report before leaving and for the log writer
  to publish that request before counting it.
- English and Chinese controls showed the live count on first opening.
  The tooltip cleared the top of the button. A 12-row test roster in one
  client showed eight names and four more by wheel, including duplicate
  and long names. A backing isolated the list from the biography. It hid
  on pointer exit and was destroyed on disconnect. The larger roster was
  simulated. Multi-row geometry is covered by `LoadingPartyLayoutTests`
  through 64 seats. The live sessions had up to three players.
- The solution built and passed 9,077 functional and 1,010 normative
  tests. All 23 focused tests passed again after the backing change.
  The Release plugin and suite builds and the format check passed.
