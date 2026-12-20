# World markers and quick pickup

- Status: In progress
- Priority: Medium
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 3 | visual + machine | Show a circular pulse, urgent double-click exclamation and direction arrow to another player. Verify on-screen, off-screen, expiry and a single urgent result. |
| 14 | machine + visual | Use middle mouse for quick pickup without a simultaneous ping. Cover empty ground, unavailable/full, held input, map, modal UI and normal item custody. |
| Follow-up | visual + machine | Compare native right-drag onto self with dragging a ground item onto a teammate. Reuse the rounded target highlight and timed inventory opening where possible. Verify cancel, switch target, move out of range, denied access and exactly one transfer to the requested slot. |

## Verification

Pending investigation and paired verification.
