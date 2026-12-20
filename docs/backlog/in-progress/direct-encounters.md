# Encounter and sound fidelity

- Status: In progress
- Priority: High
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 12 | machine | Relay airdrop keypad tones, including clear, as audible game cues from the keypad. Teammates can recognize the keys by ear. Check near and distant listeners, one native play for the operator, and no replay on join. |
| 15 | machine + visual | Kill a merchant, then damage and break the corpse. Both views must agree on removal and single drops. |
| 15a | machine | Repeated damage to a still-present body must commit zero health once, survive save and load and never suppress a later removal. Reject non-finite values. |
| 16 | machine | Compare near, far and off-screen turret attacks against either subject. Check source, range and playback count per listener. |
| 17 | machine | Separate sonic charge, discharge, miss and local hit; no false personal hit on a bystander. Count actual audio plays, not just unique clip names. |

## Verification

On 2026-12-20 two isolated IP clients ran the same development build
(`58d0fe8f6-dirty`, Game Adapter SHA-256
`8850DBAE45754CEA312CF52E16F37745D3D0F06D44C94FA5E92C16C5FBEB3DA3`).
Both passed the 359-target patch check. The sound recorder counts calls to
the native player, not the perceived loudness at a listener's speakers.

- 12: the operator and listener each played 7, 7, clear, clear, 2 once per
  key, with either peer operating the pad. The two `beep7` calls came from
  the UI only on the operator and the capsule only on the listener, even
  with the listener about 144 units away. Late-join exclusion is covered
  by the event archive tests.
- 15: lowered a friendly merchant from 1250 to 15 health on the host.
  Both saw the native death transition, empty stock and a hittable corpse.
  A guest unarmed hit removed it on both. The 11 items in a 15-unit radius
  matched by type and instance, including five stock drops and five body
  drops. Both worlds went from 349 to 359 items. The temporary glow count
  expires independently on each client.
- 16: terrain blocked the first ceiling mounts. In a clear shaft, after
  priming the tracking timer and moving a body through the sight line,
  both clients played one rifle shot per firing with the observer about
  90 units away, in either direction. A moving pass that did not fire on
  the host produced no report. The wall turret was checked separately:
  warning, then one shot, with damage confined to the target.
- 17: with two clear targets each client played one charge and one hit,
  with hearing loss and bleeding. At 29 units behind cover the observer
  heard only the charge and took no damage. Moving behind cover after
  acquisition gave the target one native blocked sound with no damage;
  the remote observer at 113 units heard neither cue.

The setup moved players and placed stock hazards. Normal hit resolution
and audio playback were not substituted. The save/reload check for 15a
and player listening impressions are separate from these observations.
