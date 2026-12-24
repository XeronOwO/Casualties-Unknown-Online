# Split the oversized Online UI views

- Status: Done
- Priority: Medium

## Design

`docs/design/surfaces/online-window.md` defines the pages visible for the
current session. `docs/design/surfaces/quick-panel.md` defines the smaller
panel and its selected teammate. Keep their input and target selection
independent when extracting the common layout code.

## Evidence

`SourceShapeGateTests.Architecture_OneTopLevelTypePerFileAndAggregateLimits`
reports 608 aggregate lines for
`CasualtiesUnknownOnline.GameAdapter.OnlineUi.OnlineUiPanelView` and 603 for
`CasualtiesUnknownOnline.GameAdapter.OnlineUi.OnlineUiWindowView`, against a
600-line ceiling. The types share presentation and layout responsibilities,
but each is one of the player's UI renderers. This is a maintainability and
verification-gate issue, not evidence of a player-visible defect by itself.

## Work

Extract coherent layout or reconciliation responsibilities so both types fall
under the gate limit. Preserve the existing player-visible layout, input
ownership, row ordering and native control behavior. Remove the matching debt
entries after the gate confirms both types are below the ceiling.

## Verification

Run the focused source-shape gate, affected Online UI tests, solution build,
full solution tests and format verification. Review all panel and window
callers before changing shared behavior.

## Design decision, 2026-12-25

A player can be editing a field or switching tabs in the full window, choosing
a teammate in the quick panel, interacting at the pointer, or reading a sleep
or riding status while moving. The surface host creates five distinct views.
Reapplying unchanged rows must keep the field, focus, open popup and selector
intact. Changing pages, losing an action or closing a panel must remove only
its own stale controls. Reopening a hidden panel reuses its controls. A panel
that closes under the pointer still reports its own hover exit.

Use one row reconciler per surface. Share view reuse, width measurement, wrap,
paired ownership, spacing, sibling order and stale control removal. Each
instance owns its list and view source. Keep inline packing and popups on
the full window, and the panel's title, fitted width and anchor on the panel.
Retain the window's separate tab and scroll handling. Both original bodies
repeat the same operations in this order. Extracting a helper for a few
constants would leave two versions of control placement to drift apart.

Keep existing source mutation checks for row ownership and layout, pointing
them at the actual implementation. Check that each surface calls it with its
own content parent and policy. Use the existing interaction evidence for
unchanged paths. A change to visibility, layout policy or input ownership
requires the corresponding play scenario to be checked again.

## Delivery evidence

The surface host creates independent window, quick panel, context menu,
sleep and riding views. Each now owns one `OnlineUiRowReconciler` (134 lines).
`OnlineUiWindowView` dropped from 603 to 463 lines and `OnlineUiPanelView`
from 608 to 490. Both recorded exemptions are gone. The 88 source-shape
checks passed with an empty debt ledger.

The focused UI checks found two reset mutations still pointing at the former
implementations. Repointed them and added independent call-site checks.
The solution build and format verification passed. Full tests passed
8,164/8,165 and 919/920 before splitting the row tests from the window tests
and shortening the index link. The affected 44 functional and 108 normative
checks passed afterward, including the case budget, row mutations and ticket.

Both isolated IP clients verified 366 targets on the b5a066e64 development
build with adapter SHA-256
`9FC87C0F95DFCD1BEEC7C0C504A931A2D25E1CCE23626340424D1652ED65D3B0`.
In `riding-hud-stop` only the rider saw an enabled button naming the carrier.
A virtual pointer press ended the relation and removed the button.
The initial settings check confused the virtual input provider answering a
query with the key being down. A released W reported `answered=true` and
`held=false`. Settings, spectating and the two remote modifier checks now
use the same explicit reading of ownership and held state.

The corrected `settings-page` and `spectator-presentation` both passed on
the same installed build. W produced movement before opening the window.
Releasing it inside the window left moveY at zero both there and after close.
The Preferences page contained 52 text nodes. At 1280 by 770 the roster,
Preferences headings, right-aligned dropdowns, checkbox and scrollbar stayed
inside their content area with distinct tab and page rows. Spectator input
drove neither body. A blocked walk required the case's placement fallback
for the camera sample. The riding result is from the live control and
relation checks. The two remote modifier assertions were reviewed and built
without replaying unrelated inventory scenarios.
