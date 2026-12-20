# Character choice and story progression

- Status: In progress
- Priority: Critical
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 2 | visual + machine | Host and guest choose different characters before play via the native selection flow. A guest cannot start the shared world; continue must retain each character. |
| 2b | visual + machine | Use the guest's native Play button for a one-run choice. Play Exp, return to the same lobby without choosing, then start a fresh world: prompt again and accept Milky. Compare with continuing a save, including a player without a saved character. |
| 2c | machine | Joining while both players are at the menu does not send world re-entry requests. Joining an already-running world still recovers from a lost invite with bounded requests. |
| 18 | visual + machine | Jump to layer 10 together. Both stand at the intended top entrance, clear of solid blocks, with the same generation. |
| 19 | visual + machine | Layer 12 dialogue distinguishes the researcher from the test subjects in each view. |
| 20 | machine + visual | After the researcher falls, compare health, escape phase, red lights, music, focus and jumping on host and guest. |
| 21a | machine + visual | Split only a mixed party. Read each actual chip, including removal by a mod. After dialogue, guide chipped subjects to the normal door and tell unchipped subjects why attacks are locked. Do not send anyone through automatically. |
| 21c | machine + visual | Each chipped subject leaves play on triggering the door ending. The last departure unlocks attacks immediately, without waiting for the ending to finish. Earlier hits must not start escape later. Chipped subjects finish their own stories and watch the escaping group. Swap host and guest roles; also check multiple departures and disconnects. |
| 21b | machine + visual | All chipped: keep the normal door and story together, with no early ending or split. All unchipped: escape as one group. |
| 22 | machine + visual | Freeze bodies during layer 11 ascent and story scenes. Wait for every relevant participant, not finished spectators. Exercise different completion orders, leave and retry without early menu return or a stuck barrier. |

## Verification

**2c** On 2026-12-20, native-code tracing confirmed the host scene is
applied to session membership by the handshake before session activation. The
old join window ignored that fact and repeatedly requested re-entry while both
peers were at the menu. Join recovery now arms only when the handshake confirms
the host is in a world; a later host-entered-world scene report still handles
the opposite arrival order. A new state-machine test protects a menu join; a
sandbox pair verified the native new-run and guest-choice flow. The dropped-
invite recovery path remains covered by existing window tests; its separate
live scenario is still pending.

Other rows remain pending investigation and paired verification.
