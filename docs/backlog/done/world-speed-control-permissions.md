# Permission for manual world-speed changes

- Status: Done
- Priority: Medium
- Source: 2026-12-20 follow-up.

## Design

Read `docs/design/surfaces/world-overlays.md` for the in-world control,
`docs/design/mechanics/sleep.md` for automatic sleep acceleration, and
`docs/design/model/authority-and-judgement.md` for host-owned authorization.

Add a host-owned online setting for who may manually change world speed from
the lower-right control or the gamerule command:

- `Disabled`: no member may manually change it.
- `HostOnly`: only the host may manually change it.
- `Anyone`: any current member may manually change it.

The default is `Disabled`.

Permission is based on origin, not the native method's `switchSound` flag:
the speed hotkeys and lower-right settings control are manual; scripted story
and injury sequences have identical native flags but are not player requests.
If permission is revoked during a manual acceleration, return the shared
clock to normal on the next host policy step, while the existing sleep
acceleration/restoration still takes precedence.

The setting is part of the online configuration, can be changed during a run,
and is synchronized to connected members without restarting. UI visibility is
feedback, not authorization: the host must enforce the same policy when it
receives a change request. Choose a gamerule name consistent with existing
world-time rules and route it through that same policy.

This policy applies only to manual changes. It must not gate the existing
automatic speed-up while every living player sleeps or the automatic restore
when that condition ends.

## Acceptance evidence (2026-12-21)

- The host's online setting defaults to `disabled`, is exposed in the Admin
  rules surface, is saved through the host's configuration entry, and is
  available to `/gamerule manual_world_speed_permission`. Existing unit tests
  cover the default, the three accepted values, invalid values, host/member
  command changes, and live rule replication. `HostRuleReplicationTests` also
  checks differing local settings, a live host change, leaving the old session,
  and a new member receiving the new host's setting.
- `world-speed-permission` passed in a fresh two-client local IP session using
  isolated clients. Both staged deployments verified 58 files against the
  Debug/Acceptance build `0.1.0+206a7b204710ba8c5f08c158c6d0f7e845338d03-dirty`.
- The case exercised the native speed hotkeys and the game's lower-right speed
  buttons on both clients. A read-only recipe resolved each live button's
  clickable rectangle and confirmed its `PlayerCamera.AutoTimeScaleSet` event;
  Acceptance `VirtualInput` clicked at the returned center rather than using
  guessed screen coordinates.
- With `disabled`, both clients' manual key and button requests left both
  clocks at `Normal`. With `host_only`, the member's button was refused and
  the host's button changed both clients to `SuperFast`. With `anyone`, the
  member's button changed both clients to `Fast`. A member-started `SuperFast`
  acceleration returned both clocks to `Normal` when the host revoked access.
  With manual access disabled, both forced sleepers still entered the native
  25x acceleration; waking one restored both clocks to normal.
- The live case took 29.2 seconds and recorded 0 warnings and 0 errors on each
  client during its case window. Outside that window the run had 4 host and 2
  member warnings, with no errors; those lines are not counted as clean case
  logs and remain outside this ticket's verdict.
- Focused automated regression checks passed: 153 tests across world-time
  policy, gamerule validation/replication, host-rule UI, configuration
  profiles, and census/value handling. Relevant source paths are
  `src/CasualtiesUnknownOnline.GameAdapter/World/WorldTimeSync.cs`,
  `src/CasualtiesUnknownOnline.Plugin/PluginDependencyRegistrar.cs`,
  `src/CasualtiesUnknownOnline.Plugin/HostRulesConfigEditor.cs`,
  `tests/CasualtiesUnknownOnline.AcceptanceSuite/Cases/WorldSpeedPermissionCase.cs`,
  and `tools/acceptance/recipes/world-speed-control-state.cs`.

## Limits

The live run used an isolated IP-direct pair, not a Steam session or the
owner's physical game session. The behavior under test is covered live over
IP and through unit-level host-rule join/session-boundary tests; Steam transport
was not separately exercised for this setting.
