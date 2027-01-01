# Party readiness

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Case 53

## Design

Wait for character confirmation before the party starts loading.

See [`docs/design/model/session-lifecycle.md`](../../design/model/session-lifecycle.md).

## Run sheet

A guest who had not chosen a character could back out of the picker
opened by a host start. The host saw two Experiment portraits, waited
through the 30-second world entry timeout and entered alone. The guest
could choose later from the main menu and join the running world.

- [ ] Keep ordinary voluntary selection dismissible. For a host-initiated
  choice, disable Back and cover equivalent cancel inputs. Restore a safe
  exit when the start is cancelled or the room ends.
- [ ] Show the number of confirmed choices and the current party size on
  the ready button, for example `1/2`. Count each participant once.
  Update the count for changes of choice, joins, disconnections and retries.
- [ ] Wait for all participating players to confirm before starting the
  shared load. Exercise a selection lasting longer than 30 seconds. The
  world-entry timeout must not turn someone still choosing into a late join.
  Preserve recovery from a genuinely interrupted load and normal late joins.
- [ ] Check both loading views against the actual participants and their
  confirmed characters. An unknown choice must not look like a confirmed
  Experiment. Cover preselected, mixed and initially unselected groups,
  including more than two players and multiple rows.

## Current layout

Seats fill each row from left to right. The right half faces left, with
the middle seat in an odd row facing right. Further rows sit above the
first. Four people occupy three seats plus one in the opening pod and
a single row on open ground. The current unknown slot can display a
dimmed first sprite. Check the timing and choice data before assigning
the cause of any duplicate portrait.

The host log independently confirms one forced start with one member
still outstanding at 30 seconds. Separate character selection from an
actual post-confirmation loading timeout in the reproduction.
