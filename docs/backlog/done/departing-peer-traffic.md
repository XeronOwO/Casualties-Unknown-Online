# Delivery during departure

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/model/session-lifecycle.md`](../../design/model/session-lifecycle.md)

## Observations on `97b841330`

One ten-second host interval recorded 584 failed sends totaling 386,415 bytes, including 395 committed batches, all for a departing peer. Two lobby reads marked the peer absent before removal. The other guest received consecutive revisions. No outage for that guest was established.

## Player outcome

A member who loses the direct connection can return through the usual
handshake. A missing name in a lobby sample alone has no effect on
delivery. The host keeps the normal removal grace while it stops
sending to a closed link. The remaining member keeps receiving each
world change, and a returning player receives the current world.

## Run sheet

- [x] Check which work continues after the transport closes and before lobby removal. Preserve the grace period for transient lobby omissions.
- [x] Compare attempts and processing for the departing and remaining members and verify rejoining still receives a complete state.

## Result

A closed direct socket left a valid roster entry for up to three
lobby samples. The sender was still encoding and attempting each
message. It now checks the current connection before writing, and
broadcasts encode once at the first eligible recipient. A connected
transport refusal still counts. The checkpoint path skips a closed
link before building a snapshot. A new lobby clears absence counts,
and removal clears the old link's pending drop.

The closed-link regression failed before the change. All 452 focused
tests passed after it, including 584 broadcasts to one live and one
closed link, restoration, real refusals and transient lobby omissions.

Run `two-member-departure` on a fresh owned direct host and two
members. All loaded `0.1.0+88136c8fc-dirty` (plugin SHA-256 prefix
`E6F9B3E6339F`, runtime `FFC260610AEF`, 375 verified targets each).
Over 6.66 seconds from confirmed closure through roster removal,
the host counter for the closed member stayed at 101 sends and
zero failures. Sends to the other member rose from 191 to 357
with zero failures. That member received a new fruit and saw it
at 0.49974 condition before removal. The same returning identity
saw one fruit at 0.49878 after decay. Its final bite removed it
on all three clients. Temporary inventory warnings during entry
cleared on their own. All three reported 349 rows, 349 objects
and zero mismatches on rejoin. Steam has no direct socket table
and retains its existing handling. This run exercised direct IP.

The full gate run also caught a redundant session-end subscription
for enemy attacks and stale enemy and trap coverage entries. The
existing session binding now clears the same ledger. After that
wiring change, 668 focused tests, all 948 gates and the scoped
format check passed. The three-client observation above predates
that cleanup.
