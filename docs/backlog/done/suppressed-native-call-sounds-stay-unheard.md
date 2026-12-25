# Sounds whose native call is suppressed never reach the peers

- Status: Done — every row is judged. Rows 1-6 PASS with counted listener-side readings, rows 7 and 8 unchanged, and row 4b
  closed by a fix: the game's own gore clip was not played on any peer when a REMOTE limb came off (the native
  `Limb.Dismember` never runs on a clone), and `CloneLimbRenderer` now makes that call on the flag's false-to-true
  transition (read back as `gore1|gore|gore5` on a peer that heard nothing before it).
- Priority: Low
- Category: Audio sync / report coverage
- Source: the 2026-09-26 census of `done/unhooked-item-and-body-sound-families.md`.

## The gap

Both remaining rows share one shape: a native call that WOULD play the clip does not run on any side, so the
character-sound capture — which reports only a sound the native call actually played, and never invents one — has nothing to
carry.

- **Remote limb treatment.** The operator drops a medical item on the displayed limb; while the remote medical view is open
  the native `PlayerCamera.ApplyWoundItem` is blocked (`RemoteMedicalBlockApplyWoundItemPatch`), so the item's own
  `useLimbAction` never runs and its clip plays on no side — not for the operator, not for the patient, not for a third
  peer. Carrying it means the medical domain deciding to play a clip the native path never played, and deciding where.
- **World-item ground impact.** `Item.OnCollisionEnter2D` plays `drop` plus a block step sound and spawns dust; on a guest,
  `NonAuthoritativeItemImpactPolicy` suppresses the whole collision effect on its non-authoritative copy, so a guest hears
  nothing when a world item lands — its own drops included. There is no acting player to attribute the sound to, so it needs
  a world-event carrier, not a call-identity scope.

## Where it lives

**The world-item impact is carried, sound AND dust**: `Item.OnCollisionEnter2D`'s own clip and dust now ride the world-event
carrier, so a guest hears and sees a landing it never ran itself.

The decisions and the per-row readings are in [recorded checks](#verification-by-build),
`docs/evidence/selfchecks/presentation/suppressed-native-call-sounds-stay-unheard-selfcheck.md`, and the character-sound
family's own tickets (`done/unhooked-item-and-body-sound-families.md`,
`docs/architecture/remote-inventory-native-parity.md` §3.4). The row tables and cycles this ticket used to carry are in its
git history (`git log --follow -p`).

## Verification by build

- **2026-10-01, build `a91ca24a0`**. This run drives neither. Named in the ticket's `- Acceptance (20261001-l):` bullet.
  - Passed — Injections, the AED and the manual defibrillator play no 3D clip.
  - Passed — A world item lands on every client. Both guests replayed `kind=PlushSqueak … index=12` (12 each) — one per native collision of the authority's plushie.
  - Passed — A remote-driven item use stays the owner's own.
