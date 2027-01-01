# Trader storefront

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 17, 19, 25

## Design

Make stock, prices, controls and the last purchase reachable.

See [`docs/design/cross-cutting/surface-composition.md`](../../design/cross-cutting/surface-composition.md).

## Run sheet

- [x] **17** — Reach and buy the last actual entry in a long stock list by scrolling. Check the extent and hit targets after stock changes, switching merchants and resizing.

- [x] **19** — Compare with the native layout. Keep bargaining clear of reputation and prevent the middle actions from covering the survivor text. Verify readable, clickable controls in both languages.

- [x] **25** — Trace a Geofruit entry with an untranslated name, a cost label without an amount and weight 12.5u in a translated shop. Distinguish genuine stock from a template or stale row. Only real products should be visible and each needs a localized name, valid price and correct weight.

## Interaction and diagnosis

Keep the merchant's stock, the action column, the give target and the
player's inventory visible together. Use the existing buttons, drag
target, tooltips and selection order. Resizing should keep the list at
the current end and preserve a usable purchase target. Check both a
long list containing add-on items and a different merchant.

The inventory exception in [trader state](../in-progress/trader-session-consistency.md)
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

## Live checks

Use two windowed Release Acceptance clients with Casualties Craft on a
direct-IP Paradise run. Stage reachable standing positions, open the
same merchant via native use and compare the visible rows with the
current offers using `trade-drive` in panel mode. Scroll with
`virtual-wheel` and click through `virtual-input`.

- **17.** On `165ad2b3d` both clients agreed on 24 offers including two
  add-on entries. Four host sales credited 56. The Chinese guest scrolled
  to the last offer and clicked the rifle magazine for 46. Only that
  customer received it. Both saw ten credits and 23 items. The new last
  offer was bleach. The list stayed at its end through a change from
  1280 by 770 to 1024 by 768. The final button still worked and the
  unaffordable attempt cost two reputation. The English host reached
  the same offer at 1280 by 720. The guest then reached the last wrench
  at a different trader with 17 products including three add-on items.
- **19.** Both customers could click Haggle. At the three sizes above
  it cleared the reputation card by about 17, 11 and 16 pixels respectively.
  The action column cleared the give target by at least 38 pixels.
  A four-by-three check exposed a low inventory heading. On
  `ae5bc6f03` the heading stayed centred above the weight display
  at the ring's scale and the native return offset was preserved.
  The two random bargaining outcomes are tracked in the reopened
  [state ticket](../in-progress/trader-session-consistency.md).
- **25.** An incomplete product template explained the placeholder fruit.
  With the game and CUO languages both set to Chinese on the guest, both
  quiver rows used their localized names. A separate first-contact race
  left 16 of 23 host prices stale on `ae5bc6f03`. Resetting the meeting
  flag and displaying 100 before the next render reproduced 20 stale
  prices and a half bar at 137.53 on the host. All guest rows matched.

On `a912fae28` both clients verified 61 installed files and 387 patch
targets. The native render callback now refreshes only the open trader
when a greeting or wake changes offers. Stage the meeting flag as above,
then stage a wake by setting the previous sleep flag with an awake,
rested host. Both clients agreed on 117.35 and then 125.35 reputation,
bar fractions 0.587 and 0.627, and all 21 visible rows including two
add-on products. The last magazine cost 28 on both. The new panel check
compares each visible row with its actual sprite presence, name, price
and weight, accounting for collapsed groups. Neither log showed a refresh
exception. These checks cover the two stock locales and tested aspect
ratios. They do not certify arbitrary language packs or portrait views.

The initial layout passed 8,915 functional tests. The one source shape
failure was fixed by nesting the layout calculation. Subsequent targeted
runs passed 214 functional and 94 normative checks and formatting.
