# Split the oversized Online UI views

- Status: Todo — Not started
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
