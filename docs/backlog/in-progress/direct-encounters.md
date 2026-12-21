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

**Host-log follow-up, 2026-12-20:** the supplied one-hour host log was 41.7 MB
and 166,979 lines. It contained 146,230 warnings; 144,545 were three
repeated enemy-kernel rejections of finite negative native health during
overkill. `EnemyStateCapture` was copying `BuildingEntity.health` directly,
so the host retried the same rejected upsert on every state publication. The
kernel's non-negative invariant is correct; the native-to-replicated boundary
now maps finite overkill to zero while preserving non-finite values for
rejection. The focused boundary tests passed 5/5; the full solution test run
passed 7,894 Runtime tests and 897 Normative gates. The paired
live result below confirms the overkill removal path and no new host warning;
save/reload and a still-present native entity with negative health remain open.

The same log also contains 1,149 one-row `RowWithoutObject:Carried` custody
warnings at the projection's one-second sampling rate. The first corresponding
character divergence identifies a water bottle leaving the member's snapshot
without an item event after a menu/world transition; the kernel row remained
carried for about 19 minutes. The log does not establish whether the item was
consumed, dropped, or lost during character replacement, so this is tracked as
a separate custody investigation in `direct-custody.md`, not attributed to
audio or merchant removal.

**Negative-health overkill probe, 2026-12-21:** A sandbox IP-direct pair ran
`0.1.0+6dad0ff25ea3477bfead6bcc8c68008aca748d00-dirty`. The host's native
explosion path took one real
shadecrawler from 100 health to -87.164 at range 1, with the host body 90.962
units from the blast. Both enemy tables then contained 83 rows instead of 84;
the killed enemy was absent on both peers. The host log remained at five
warnings total; no new warning appeared after the blast. This confirms that clamping did not
block an overkill removal. It does not exercise save/reload or a native entity
that remains present after its health becomes negative, so those parts of 15a
remain pending.
