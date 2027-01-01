# Sleep acceleration

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 27

## Design

The host sets automatic fast-forward in the World section of the room
rules. Members can see the effective choice. The same values apply through
the rule templates, the host configuration and `/gamerule sleepAcceleration`.

- **Everyone asleep or unconscious** includes a mix of sleep and knockouts.
- **Everyone asleep** excludes knockouts without sleep.
- **Never** prevents automatic acceleration even while everyone sleeps.

The host checks all living players in the world each update. Spectating
does not change the state of a body. An awake player, an unknown body or
no living players prevents automatic acceleration. Death and leaving the
world remove a player from consideration. The rule follows new arrivals.
Manual speed permissions and recovery rates are independent.

See [`docs/design/mechanics/sleep.md`](../../design/mechanics/sleep.md).

## Run sheet

- [x] Establish the default from native time progression during ordinary sleep and loss of consciousness without sleep. Record the build and decisive evidence. Use the observed distinction to explain the rule in both languages.
- [x] Reproduce simultaneous knockouts from turret head hits. Only the first mode should speed up the world in this case. Verify all three modes. Cover mixed sleep and unconsciousness, all asleep, waking, recovery and an awake participant.
- [x] Change the rule during a session. Check the effective time scale on both ends, including on join, disconnect, reconnect and after restoring the room settings.

## Verification

Build 27388784, `Assembly-CSharp` SHA-256 prefix `5F6C7BB747CD`.
In the native assembly, `Body` targets at most 10 consciousness during
sleep. `TurretScript.Shoot` sets consciousness to zero on a sufficiently
strong head hit without setting the sleep flag. `PlayerCamera.HandleUnconsciousScreen`
tests consciousness below 20, fade and motion, regardless of the cause.
`SetTimeScale` uses 25× or 3.5× when dying. That code establishes the
default, `unconscious`. The room uses body state rather than individual
camera fades. The old policy also accelerated at exactly 20. The regression
test now requires a value below 20.

Two isolated direct-IP peers ran Release Acceptance from `744b3ee76`
plus this change. Both loaded 388 verified patch targets. SHA-256 prefixes
for the clock run were `8AA958F53C59` (plugin), `67E5D4DC89D8` (adapter)
and `6AB1C885055F` (runtime).

- `world-speed-permission` passed. Manual inputs respected all three
  access levels and sleep still accelerated with manual input disabled.
- `sleep-acceleration` fired the native turret shot routine on each body.
  Both heads took damage, both consciousness readings reached zero and
  neither player slept. The fixture limited recovery after the hits to
  keep the two knockouts observable. Both clocks read 1× for `sleeping`,
  25× for `unconscious` and 1× for `never`. With one player sleeping and
  the other knocked out, switching from `unconscious` to `sleeping` changed
  both clocks from 25× to 1×.
- With both asleep, toggling `sleeping` to `never` and back produced
  25×, 1× and 25× on both ends. Waking the guest stopped acceleration.
  The test lowered energy recovery during rejoin to keep the host asleep.
  The sleeping host ran at 25× after the awake guest left. Both ran at
  1× after rejoining the same world, with `sleeping` still active and the
  host still asleep. Both settings were restored. No error was recorded.
  The case observed the expected transport loss during disconnect and a
  separate item custody warning during setup.
- `contextual-help` checked the new hint in both languages on both
  peers, including the viewport edge. All 28 targets passed. This check
  used plugin `418E36E2DA4A`, adapter `1BD4CB338781` and runtime
  `1E5B40EDCDAE`. The launcher backed up the sandbox configurations.
- The initial English dropdown clipped the first two choices. Selecting a
  different mode also shifted the control. With the final plugin
  `C1350C1CEE40` and the same adapter and runtime, virtual pointer input
  opened both localized lists at 1280 × 770. All three entries fit. The
  control stayed at x = 731.97 through each selection and reset. Choosing
  sleep only in Chinese and never in English updated the guest and the
  host configuration. Reset restored `unconscious` on both clients.

The Release build, 9,018 functional tests, 1,010 normative gates and
solution format check passed. After widening the slot for the Chinese
reset caption, the Release build and 1,013 focused tests passed again.
The clock run used staged hits and a temporary recovery rate in a
direct-IP test session. It does not measure public network latency.
