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

## Interaction and diagnosis

Keep the merchant's stock, the action column, the give target and the
player's inventory visible together. Use the existing buttons, drag
target, tooltips and selection order. Resizing should keep the list at
the current end and preserve a usable purchase target. Check both a
long list containing add-on items and a different merchant.

The inventory exception in [trader state](../todo/trader-session-consistency.md)
aborts before the stock height is set. On `8c3f23563` the guest
scrolled through 11 offers, bought the final bag and saw the new last
row. Both stocks fell to ten. The native height calculation works once
all rows finish, so keep it.

The native layout anchors the action column to the left and the
reputation card and give target to the centre. There was no CUO
repositioning in trade. At 1280 by 770 the haggle button covered 28
pixels of the reputation card and the secondary hand label ran off the
right edge. Keep the merchant controls together at their design spacing
and reserve room for the separate native inventory and its slot labels.
