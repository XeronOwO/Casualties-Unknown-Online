# Online UI ergonomics and detail pass

- Status: Review — automated implementation checks pass; real-game interaction and visual evidence remain open.
- Priority: High
- Category: Online UI / usability
- Source: Owner request (2026-12-18): "整个 UI 的细节问题很多，你要好好检查一遍，顺便在设计上、交互上做些优化，使得更符合人类思维，而非代码思维。"
- Related: `../done/online-ui-layout-and-input-detail-pass.md`, `../done/online-ui-art-and-controls-overhaul.md`, `../../evidence/selfchecks/ui/online-ui-polish-selfcheck.md`

## Design

- Start from [UI and settings](../../design/game/ui-and-settings.md) and [quick panel](../../design/surfaces/quick-panel.md) (`docs/design/game/ui-and-settings.md`, `docs/design/surfaces/quick-panel.md`): the fixed viewport owns its frame while the page content scrolls inside it.

## Problem

The owner reports several visible interaction defects in the Online UI:

- Clicking an open dropdown field does not close it; choosing an option is the only way to dismiss it.
- A long option list is cut off. It has no usable scrollbar and the wheel does not reach options below the visible portion.
- The selected value and popup options use different text sizes.
- A bright border frames the moving content instead of the fixed viewport that clips it.
- Other spacing, hierarchy, feedback and interaction details need a deliberate whole-surface review.

These are user-facing outcomes, not claims inferred from compilation or log output. Trace each one to the owning control, layout or input path before changing it.

## Intended behavior

- The open field toggles its popup closed when clicked again. Clicking elsewhere, pressing Escape or choosing an option also closes it; opening another field never leaves two active popups.
- Every option remains reachable when the list is taller than the available space. Pointer-wheel scrolling works over the list, and a visible scrollbar/position cue appears when scrolling is possible. The list opens above or below its field according to the space available and remains attached while the page scrolls or the window moves.
- The field value, option labels and other controls use a consistent type scale and alignment.
- The frame belongs to the fixed viewport edge. Scrolling content has no second bright frame around it.
- Pages use a consistent visual hierarchy, spacing, focus/hover/disabled feedback, dismissal behavior and pointer/keyboard navigation. Controls communicate their state and do not hide choices behind unrelated content.
- The implementation may replace the current control or layout arrangement when that produces a simpler, more predictable surface. Preserve useful game-native art and interactions where they improve the result.

## Work

1. Reproduce each reported defect on the current build or an isolated control fixture and identify the responsible Unity objects and event handlers.
2. Review every Online UI page and shared surface at representative screen sizes, checking clipping, text, alignment, scrolling, popup layering, click-through, keyboard behavior and state feedback.
3. Correct the underlying control/layout ownership instead of adding per-dropdown exceptions.
4. Add focused behavior tests for popup toggling, outside click, Escape, option selection, scroll reachability, scrollbar visibility, typography parity and viewport framing.
5. Verify the finished UI in the real game with screenshots and direct pointer/keyboard interaction. Do not enter a world or test multiplayer for this UI pass.

## Done when

- All intended behaviors above pass focused tests.
- Every Online UI page has been visually reviewed, not just the log-level control.
- A real-game capture shows the fixed viewport frame and complete dropdown behavior; the longest list can be scrolled to its last option by wheel and scrollbar.
- The capture and report identify the build and screen context. Build success and logs alone do not close this ticket.

## Current verification

- The dropdown implementation uses TMP_Dropdown's native template and Unity's ScrollRect/Scrollbar; focused source/behavior pins and the full solution tests pass.
- The re-click defect is traced to TMP_Dropdown.Show being a no-op while its list is already expanded; the toggle adapter dismisses the open native list after the native pointer handler runs.
- Real-game screenshots and direct wheel/scrollbar interaction have not been observed on the current build. This is development-stage visual verification, separate from formal automated acceptance. The active main-tree build may be deployed through `tools/deploy.ps1` and checked with `tools/verify-deploy.ps1`; formal acceptance remains commit-based under the acceptance workflow.
