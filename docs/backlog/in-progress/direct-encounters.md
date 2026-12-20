# Encounter and sound fidelity

- Status: In progress
- Priority: High
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 12 | machine | Compare local and remote airdrop key sounds against native range and source. Decide whether to relay the optional cue; avoid duplicated UI sounds. |
| 15 | machine + visual | Kill a merchant, then damage and break the corpse. Both views must agree on removal and single drops. |
| 15a | machine | Repeated damage to a still-present body must commit zero health once, survive save and load and never suppress a later removal. Reject non-finite values. |
| 16 | machine | Compare near, far and off-screen turret attacks against either subject. Check source, range and playback count per listener. |
| 17 | machine | Separate sonic charge, discharge, miss and local hit; no false personal hit on a bystander. Count actual audio plays, not just unique clip names. |

## Verification

Pending investigation and paired verification.
