# Private playtest restore with a second client

- Status: Review
- Priority: High
- Category: Live acceptance

The [December 18 measurements](../../evidence/acceptance/private-playtest-20261218.md)
separate the initial multiplayer run from the later controls. After Sandboxie
recovered, replaying a dead guest's save revealed a remote clone dropping a copy
of the local bag. The next run kept all 378 items, but the original two-character
save contained three player rows. Immediately after the IP reconnect in the
source run, the host moved four items without retiring the previous player ID.

## Design

`docs/design/cross-cutting/saves-and-recovery.md` describes why the first native
visibility check owns ground physics after Continue, why the temporary kit must
leave the slots before consciousness is restored, and why the owner saves before
disconnecting. Use the [restore rules](../../design/cross-cutting/saves-and-recovery.md)
to distinguish a legitimate later drop from a loss on landing. Only a confirmed
connection replacement retires the previous player row. The host commits this
with the item move; the guest replays both before publishing the new revision.
Rows without a confirmed replacement remain untouched.

## Verification

With a working second client, verify both ninth-layer challenges on Continue. Both
players must keep distinct starting items and both player registrations. Compare
the archived ground set with the host's first projections and the guest's objects;
no offscreen body should simulate on landing. A dead guest must recover the saved
kit without publishing an extra temporary bag. Check room exit and rejoin in a
friends-only Steam lobby, including the post-command tile change and both marked
items. Record client warnings, recovery and any remaining limits with the build.
