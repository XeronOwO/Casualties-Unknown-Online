# Trader storefront

- Status: In progress
- Priority: High
- Playtest 2027-01-01 · Cases 17, 19, 25

## Design

Make stock, prices, controls and the last purchase reachable.

See [`docs/design/cross-cutting/surface-composition.md`](../../design/cross-cutting/surface-composition.md).

## Run sheet

- [ ] **17** — Reach and buy the last actual entry in a long stock list by scrolling. Check the extent and hit targets after stock changes, switching merchants and resizing.

- [ ] **19** — Compare with the native layout. Keep bargaining clear of reputation and prevent the middle actions from covering the survivor text. Verify readable, clickable controls in both languages.

- [ ] **25** — Trace a Geofruit entry with an untranslated name, a cost label without an amount and weight 12.5u in a translated shop. Distinguish genuine stock from a template or stale row. Only real products should be visible and each needs a localized name, valid price and correct weight.
