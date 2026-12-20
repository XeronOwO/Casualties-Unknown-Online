# Permission for manual world-speed changes

- Status: Todo
- Priority: Medium
- Source: 2026-12-20 follow-up.

## Design

Add a host-owned online setting for who may manually change world speed from
the lower-right control or the gamerule command:

- `Disabled`: no member may manually change it.
- `HostOnly`: only the host may manually change it.
- `Anyone`: any current member may manually change it.

The default is `Disabled`.

The setting is part of the online configuration, can be changed during a run,
and is synchronized to connected members without restarting. UI visibility is
feedback, not authorization: the host must enforce the same policy when it
receives a change request. Choose a gamerule name consistent with existing
world-time rules and route it through that same policy.

This policy applies only to manual changes. It must not gate the existing
automatic speed-up while every living player sleeps or the automatic restore
when that condition ends.

## Verification

1. For each policy, try the lower-right control as host and guest and try the
   equivalent gamerule operation. Verify accepted changes synchronize live
   and unauthorized requests cannot alter host or guest world time.
2. Change the policy during a run and verify subsequent input follows the new
   value without restarting or leaving stale controls enabled.
3. With manual changes disabled, have all living players sleep and then wake
   one. Verify automatic acceleration and restoration still work on both
   peers. Repeat while manual changes are host-only and anyone.
4. Check defaults, saved configuration, late join and reconnect behavior, and
   invalid gamerule values. Keep automatic and manual transitions distinct in
   tests and diagnostics.
