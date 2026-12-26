# Bleeding after a full bandage

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 14

## Design

[Medical view](../../design/mechanics/medical-view.md) in `docs/design/mechanics/medical-view.md`.

## Expected outcome

A fully successful wrap appears to leave only natural recovery. Separate item quality, wrap completion and wound response. Compare the same wound with and without treatment against native behavior.

## Observations on `97b841330`

The host observed 20 discrepancies between its predicted bleeding and the reported limb state. The readings alone do not identify a completed wrap or show that bleeding was overwritten. Compare the treatment and natural recovery paths at the body owner.

## Patient and caregiver

When a player completes a wrap, the selected wound should respond as
it does in solo play. The patient sees the change, the caregiver sees
the same result when treating someone else and neither loses it at the
next update. A fresh roll and a fully wound dressing are separate facts.
Compare equivalent injuries over the same game time. Check that canceling
or changing targets cannot apply the benefit to a different limb.

## Cause and reproduction

A slow wrap can spend an entire dressing step before the next character
report. The host kept its simulated bleeding and previously received only
the remaining dressing. The sound of a completed turn says nothing about
how much treatment survived that interval.

On the December 27 development build based on `c31ee7de1`, two isolated
clients started with paired non-vital wounds at 22 and fresh rolls.
The game drove each wrap at 1.7 degrees per physics step. Two seconds
after both rolls were gone the host wound was at zero, but the guest and
the host's copy of that wound both read 9.94. Untreated limbs still read
20.32 and 20.31. The adapter hash started with `262ADF7A7869`.

The owner now reports the cumulative amount actually applied per limb.
The host accounts for new portions while preserving native clotting and
the existing injury rules. A second route handles care for a teammate.

## Run sheet

- [x] Trace the full interaction from using a fresh bandage through the completed wrap and the immediate and subsequent bleeding rate.
- [x] Check self-care and teammate care as applicable on both peers, including consumption, interruption and later state corrections.

## Results on December 27

Both Acceptance clients loaded `0.1.0+c31ee7de158c5811fdfd389d9eaf5cf306ce51c1-dirty`
and verified all 375 patches. The deployment check compared 58 files.
The following identities are SHA-256 prefixes for the relevant assemblies.

- `bleeding-wrap` used adapter `FC18DC0A9E49`, runtime `9AC239ADA368` and
  Acceptance `B4A5891495B3`. Both clients used a fresh bandage through the
  native limb action and wound it slowly. Around 10.4 seconds, bleeding
  measured 10.31 and 11.33 against 21.60 and 21.61 untreated. Both treated
  wounds reached zero by 22.5 seconds and still read zero after consumption
  and a further two seconds. The host's copy agreed. The controls read
  20.31 and 20.32, with no dressing on either.
- Follow-up teammate checks exposed three more failures. Immediate use could
  precede the inventory report. A partly spent roll needed an extra step, and
  a nearly empty roll delivered too much. Reapplying whole snapshots while
  wrapping also undid healing. The host as patient still bled at 19.30 after
  8.16 seconds while the opposite direction was at 12.83 after 7.66 seconds.
  Report stock at start, charge only the remaining fraction and deliver each
  paid portion to the current wound without rewinding the patient.
- `teammate-wrap` used adapter `2DDA2EC1F455`, runtime `EB551004D9DA` and
  Acceptance `3E52BA8244F7`. Each operator opened the other player's chart,
  released the roll on the selected limb, interrupted a partial wrap and
  resumed with the same roll. After about 8.1 seconds the guest and host
  patients read 12.32 and 12.12. They reached zero by 18.26 and 18.10
  seconds with the matched controls at 21.30 and 21.29. Both charts agreed,
  both rolls were gone locally and on the host and each operation pair
  charged 216 steps. The unselected wound received no dressing.
- Repeat each case with a fresh, isolated direct pair. The fixtures supply
  matched wounds and items, then use virtual input to wind real rolls.
  The result covers ordinary rolls on these injuries. More severe
  wounds can need further treatment. The host logged 12 prediction
  warnings in self-care and 10 during teammate care. In each case the
  guest logged one inventory warning when stock changed. Neither run
  logged errors in the case window or left mismatched wound readings.

The full functional run passed 8,319 tests. After moving the patient
update into the medical handler, the solution built without warnings
and all 693 affected tests and 948 repository checks passed. Scoped
format verification passed with a workspace load warning.
