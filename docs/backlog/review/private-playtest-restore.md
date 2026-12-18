# Private playtest restore with a second client

- Status: Review
- Priority: High
- Category: Live acceptance

The [December 18 measurements](../../evidence/acceptance/private-playtest-20261218.md)
separate the multiplayer run on `95fd304d7` from the final package on `a0a109ee0`.
The final build passed the desktop controls. The second client is blocked: Sandboxie's
service stopped before dispatch, and the development account cannot start it. This
is a test dependency, not a request to change a player's installation.

## Design

`docs/design/cross-cutting/saves-and-recovery.md` describes why the first native
visibility check owns ground physics after Continue, why the temporary kit must
leave the slots before consciousness is restored, and why the owner saves before
disconnecting. Use the [restore rules](../../design/cross-cutting/saves-and-recovery.md)
to distinguish a legitimate later drop from a loss on landing.

## Verification

With a working second client, verify both ninth-layer challenges on Continue. Both
players must keep distinct starting items and both player registrations. Compare
the archived ground set with the host's first projections and the guest's objects;
no offscreen body should simulate on landing. A dead guest must recover the saved
kit without publishing an extra temporary bag. Check room exit and rejoin in a
friends-only Steam lobby, including the post-command tile change and both marked
items. Record client warnings, recovery and any remaining limits with the build.
