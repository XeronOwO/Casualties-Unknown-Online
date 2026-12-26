# Bleeding after a full bandage

- Status: In progress
- Priority: High
- Playtest: 2026-12-26 / Issue 14

## Design

[Medical view](../../design/mechanics/medical-view.md) in `docs/design/mechanics/medical-view.md`.

## Expected outcome

A fully successful wrap appears to leave only natural recovery. Separate item quality, wrap completion and wound response. Compare the same wound with and without treatment against native behavior.

## Observations on `97b841330`

The host observed 20 discrepancies between its predicted bleeding and the reported limb state. The readings alone do not identify a completed wrap or show that bleeding was overwritten. Compare the treatment and natural recovery paths at the body owner.

## Run sheet

- [ ] Trace the full interaction from using a fresh bandage through the completed wrap and the immediate and subsequent bleeding rate.
- [ ] Check self-care and teammate care as applicable on both peers, including consumption, interruption and later state corrections.
