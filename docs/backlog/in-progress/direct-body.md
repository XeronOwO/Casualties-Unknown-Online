# Body ownership and recovery

- Status: In progress
- Priority: Critical
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 1a | visual + machine | Alternate walk, jump, crouch and idle in both directions. Compare each local skeleton, input and remote pose, including with a remote panel open. |
| 1b | machine | Only one subject showers in a life support pod. Compare both bodies' contamination and disinfection, then swap subject. |
| 1c | machine + feel | Compare solo and paired water resistance, current stamina and its meter, X ragdoll in glowing algae and attack period while severely exhausted. Audit other body readers and writers crossing the same boundary. |
| 10 | visual + machine | Bleed to death and heal. Check wounds, limb decals, emitters and continuing particles on self and observer; a fresh wound must still work. |
| 11 | machine | Ride, move, dismount and change collision mode on each side without synthetic fall damage. Keep normal falls harmful. |
| 11b | visual + machine | Observe the rider and carrier in both views while idle, walking, turning and jumping. Preserve natural animation and keep the rider supported. Test automatic, safe release on carrier ragdoll, death and disconnect and check control recovery. |
| 13 | visual | Hold plant fibre and a second item; compare hand anchor, offset and rotation on both views while turning. |

## Verification

Pending investigation and paired verification.
