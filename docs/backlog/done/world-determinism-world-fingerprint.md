# World determinism / WorldFingerprint comparison

- Status: Done (batch `20261002-p` judged row 3 pass with the on-demand re-capture device, 2026-10-02)
- Priority: High
- Category: Final acceptance

Dual-side runtime world determinism / fingerprint comparison.

## Current implementation (audit 2026-09-09)

The runtime side is a **diagnostic, not a repair path**:

- One-shot FNV-1a fingerprint of the whole block table, logged once per world
  entry: `src/CasualtiesUnknownOnline.GameAdapter/Run/RunCoordinator.cs:70`
  (`private bool _worldFingerprintLogged;`), `:295` (`if (inWorld && !_worldFingerprintLogged)`),
  `:400` (`"[WorldFingerprint] {W}x{H}: ..."`), re-armed on session end (`:501`).
- There is no wire message, no peer comparison, no periodic re-sample and no
  automatic repair; divergence is only observable by comparing the two peers'
  log lines. The block-state 60 s absolute resend
  (`src/CasualtiesUnknownOnline.GameAdapter/World/WorldEventSync.cs:122-133`)
  can mask block-cell differences but is not a fingerprint comparison.
- The generation-segment fingerprints (`[GenStream]`) are the companion
  diagnostic; see `docs/history/audits/worldgen-determinism-audit.md:25-35`.

Audit rows: `docs/evidence/sync-coverage-matrix.md` R7 (verdict
`Transient-by-design`: diagnostic only) and W1 (the guest→host block gap that a
fingerprint comparison would have surfaced faster — closed 2026-09-09 by
`done/guest-block-mutation-re-report.md`).

The audit's file citations predate the extraction: the hash now lives in
`src/CasualtiesUnknownOnline.GameAdapter/Run/WorldFingerprintLog.cs` and
`RunCoordinator` only decides when to log it.

## Final-acceptance procedure

1. Host + guest enter the same layer; capture both `[WorldFingerprint]` lines.
2. Compare the eight 64-bit chunks and the total; any difference is a divergence.
3. Re-capture after a mining/placement/earthquake pass; a difference that the
   60 s block-state resend does not heal is a defect.
4. Record the result in the acceptance note.

If an automatic detector is wanted later, it is a new feature (periodic
fingerprint exchange + divergence alert), not part of this acceptance item.

## Acceptance — batch 20261001-m (Run A)

Run record: [the recorded checks](#verification-by-build).
Procedure steps 1, 2 and 4 pass (the entry fingerprint pair is identical); step 3 unproven — no
post-mutation fingerprint pair, because the one-shot log was not re-armed, so the bounded block reads are
the recorded substitute.

## Acceptance — batch 20261002-p

Run record: [the recorded checks](#verification-by-build).
The re-capture device is the committed `world-fingerprint` acceptance recipe: it calls the product's own
`WorldFingerprintLog.Log` through the plugin's logger factory, so the second pair is the product's own
line on demand instead of a re-implementation. The entry pair is identical on all three clients; after a
staged mutation pass (marker cells converged on all three) the re-captured pair is identical on all three
as well, differing from the entry pair only in the 128-row band the mutation changed and in the total.
Step 3 passes and the ticket closes.

## Verification by build

- **2026-10-01, build `e86241a5`**. Cases — 3 passed, 1 unverified.
  - Passed — Capture both peers' `[WorldFingerprint]`. The two lines are byte-identical: `1024x1024: D90C406954C18997 41DE529F12157592 B20542827DD193D8 33A0AF5BCFE0FBBF 16D5729D999A4216 729DA817AE28DFBC 5874AF063419F642 906DE1EB9D8A9114 total 71B579803C9D7767`.
  - Unverified — Re-capture after a mining/placement/earthquake pass. The mutation pass ran (placed/damaged/mined cells plus an explosion quake) and the restores reproduced it, but neither client logged a second `[WorldFingerprint]` — each peer's log holds exactly one line — so the declared re-capture could not be produced; the bounded block reads are the recorded substitute.
  - Passed — Record the result.
- **2026-10-02, build `393d79a8c`**. Cases — 1 unverified.
  - Unverified — Re-capture the two `[WorldFingerprint]` lines after a mining/placement/earthquake pass; a difference the 60 s block-state resend does not heal is a defect. The entry pair was captured and identical on all three clients — `[WorldFingerprint] 1024x1024: A42E91B44E661D7B 661F28180D7F4B2E D12E8E1CD6A34133 28A4CF5DCE34A35F 8B5D98F8D52ACF7C 59B02C3895A2403A 3B400E00CADDAFFF 04BD7B68A66B6F8F total E8EE9E5455217CDA`, re-confirming steps 1–2 of the procedure.
- **2026-10-02, build `8d7ffecbd`**. Repeat with `world-fingerprint`. Cases — 3 passed. The entry pair is identical on all three clients: `4E82B57F3E3230FB 008CE5302E65B0F1 84A1A5DB40333B76 8A47535745B057F7 AF29D327B6851F90 A67EE1E59DC4459A A240549734FF4860 927FFDABAA7B9008 total EAA3F351F86C87FC`. The mutation pass converged on all three clients (cell (514,512): air→gravel→air. Cell (515,512): air→gravel, left in place —). The on-demand re-capture — the committed `world-fingerprint` recipe calling the product's own.
  - Passed — Record the result.
