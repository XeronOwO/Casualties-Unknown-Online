# Encounter and sound fidelity

- Status: Done
- Priority: High
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

The table lists the acceptance criteria. The dated observations and their limits follow it.

| Report | Evidence | Check |
| --- | --- | --- |
| 12 | machine | Relay airdrop keypad tones, including clear, as audible game cues from the keypad. Teammates can recognize the keys by ear. Check near and distant listeners, one native play for the operator, and no replay on join. |
| 15 | machine + visual | Kill a merchant, then damage and break the corpse. Both views must agree on removal and single drops. |
| 15a | machine | Repeated damage to a still-present body must commit zero health once, survive save and load and never suppress a later removal. Reject non-finite values. |
| 16 | machine | Compare near, far and off-screen turret attacks against either subject. Check source, range and playback count per listener. |
| 17 | machine | Separate sonic charge, discharge, miss and local hit; no false personal hit on a bystander. Count actual audio plays, not just unique clip names. |

## Resolution, 2026-12-25

The kernel already clamps finite overkill once and persists a present
zero-health row. The guest wrote that value through the native public
setter. In this game build the setter calls `CheckDamage` and destroys an
ordinary local copy below 0.5 even if the host still publishes the ID.
A roster health sample must update the existing copy without running a
second attack, drop or removal. Keep actual local hit effects and explicit
authoritative removals on their existing paths.

- **15a passed.** Enemy presentation and roster restore now share the
  absolute native write. The capture boundary still maps finite overkill
  to zero and leaves invalid floats for the kernel to reject. The extended
  persistence test observed one change across 120 negative readings,
  no second zero on Continue, one removal despite two empty updates and
  a second Continue with the removal intact. All 67 focused tests passed.
- **Paired evidence.** The isolated IP case `enemy-retained` passed in
  41.2 seconds on `0.1.0+8d12ff8b3193b8e1c62c00fc07f9af25feac241a-dirty`,
  Game Adapter SHA-256
  `DFB3A29F3815D48754017D38723DB5712B9C39B2EA936CC550A8EBA12F1B5716`.
  Both clients confirmed their patches. The case counted 7 host warnings
  and 1 member warning, with zero errors. Both managed processes closed.
- The fixture used the game's indestructible branch once on an isolated
  generated shadecrawler so its native body could survive further hits.
  Subsequent damage read -12 then -42. Both clients kept their respective
  native instances, the same roster ID and exactly zero replicated health.
  The first menu cut recorded one present body and no removal for that ID.
  Continue placed it at zero on both peers. Damaging the restored body
  through the native setter removed the binding and row on both, from 46
  to 45 enemies. The next archive recorded zero bodies and one removal.
  The protected first hit was setup. No ordinary animal is made
  indestructible by the product.
- **12, 15, 16 and 17 passed within the recorded scope.** The existing
  paired observations below cover live-only keypad tones, merchant
  destruction and item identity, both turret directions and the sonic
  trap's listener-specific outcomes. The archived views on both sides
  of the merchant hit were reviewed again. The item matching evidence
  comes from the recorded scene data. The keypad and charge cues remain
  live events. The cannon's spent state is separate from the native
  listener's blocked or personal hit sound. Nothing in this change
  replaces those effects or their range checks. The earlier evidence
  measures calls, sources and outcomes. It cannot establish a player's
  subjective listening experience.

The solution built with zero warnings and errors. All 615 affected tests
and 920 normative checks passed. Format verification exited successfully
with the workspace-load warning. Neither client log contained an enemy
health rejection during the retained-body run.

## Earlier verification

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
save/reload and a still-present native entity with negative health were then open.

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
were pending at that checkpoint and passed on 2026-12-25.
