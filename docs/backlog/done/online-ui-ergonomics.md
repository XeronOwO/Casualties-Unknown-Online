# Online UI ergonomics and detail pass

- Status: Done — verified in the game at two window sizes.
- Priority: High
- Category: Online UI / usability
- Scope (2026-12-18): Review the entire Online UI from the player's perspective. Follow real tasks through each screen, including small details that affect layout, interaction and feedback.
- Related: `online-ui-layout-and-input-detail-pass.md`, `online-ui-art-and-controls-overhaul.md`, `../../evidence/selfchecks/ui/online-ui-polish-selfcheck.md`

## Design

- Start from [UI and settings](../../design/game/ui-and-settings.md) and [quick panel](../../design/surfaces/quick-panel.md) (`docs/design/game/ui-and-settings.md`, `docs/design/surfaces/quick-panel.md`): the fixed viewport owns its frame while the page content scrolls inside it.

## Problem

The owner reports several visible interaction defects in the Online UI:

- Clicking an open dropdown field does not close it; choosing an option is the only way to dismiss it.
- A long option list is cut off. It has no usable scrollbar and the wheel does not reach options below the visible portion.
- The selected value and popup options use different text sizes.
- A row with a label and its associated control leaves the control centered instead of aligning it to the row's right edge.
- A bright border frames the moving content instead of the fixed viewport that clips it.
- Other spacing, hierarchy, feedback and interaction details need a deliberate whole-surface review.

These are user-facing outcomes, not claims inferred from compilation or log output. Trace each one to the owning control, layout or input path before changing it.

## Intended behavior

- The open field toggles its popup closed when clicked again. Clicking elsewhere, pressing Escape or choosing an option also closes it; opening another field never leaves two active popups.
- Every option remains reachable when the list is taller than the available space. Pointer-wheel scrolling works over the list, and a visible scrollbar/position cue appears when scrolling is possible. The list opens above or below its field according to the space available and remains attached while the page scrolls or the window moves.
- The field value, option labels and other controls use a consistent type scale and alignment.
- In every labeled row, the label stays on the leading edge and expands into remaining space; its associated control aligns to that row's trailing inset. Do not create one fixed label column for the whole page.
- Only section headings receive a gray row fill. Ordinary setting labels and controls have no extra row background or frame; native controls keep their own frames.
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

## Findings and changes

- The game's `Special/GameSettingDropdown` already supplied a `TMP_Dropdown` and `ScrollRect`, but the live template had no scrollbar. Its 710.13-unit content height became 760.13 for two 50-unit items. Starting the template at one item makes TMP measure the actual options. Both the page and the popup now use the vertical scrollbar cloned from `Special/SettingsMenu`, without starting another settings menu. The custom page scroll, click and drag code is gone.
- The bar added a fixed 20 units to its handle and subtracted them from its travel. Removing just that vertical padding on the clone makes the visible handle match the visible fraction. Rounding the 193.4-unit template to four whole rows avoids a partial fourth choice.
- Calling `Show` on an expanded dropdown did nothing. A second click now dismisses the native list. The overlay handles clicks inside CUO that TMP's lower blocker misses, gives Escape to the list first, and dismisses a list whose field scrolls out of the viewport.
- The caption was 14 and options auto-sized from 12 to 20. Both now use 20, with space reserved for the arrow. Per-row flexible labels replace the page-wide column. The viewport owns the fixed border; only section headers are shaded.

## Game verification, 2026-12-19 UTC

Development builds of 0.1.0, identified below by source revision and installed Plugin / GameAdapter SHA-256 prefixes. Background captures used the game window at 1280 x 770, 120 DPI, with a second check at 960 x 540. This was an isolated main-menu check, not a multiplayer or in-world run.

- `301765b64-dirty` (`D2F9CE5217BE` / `FF972C8E37BD`): reviewed Home, Players, Network, Admin, Worlds, Preferences and Mods in Chinese and English. Changed the language back to Chinese. Virtual pointer clicks toggled the field, switched fields and dismissed the list outside it. Escape closed only the list. A handle drag reached the bottom independently of Unity wheel events. The two language options occupied 100 units with no visible scrollbar.
- `7bdbb1363-dirty` (`C194C9A09B19` / `0EBCEA242F3E`): checked the separate IP address and port rows, read-only admin values, and the color preview beside its name on the right. The frame stayed fixed while scrolling. Selected the last log option, None, then restored Information. Dragging the window near the lower edge made the list open above the field. Scrolling the field entirely out of view exposed a detached list, fixed in the next build.
- `e9842c2b0-dirty` (`892A4677669C` / `6A2668E0A427`): all 39 installed files matched the development build. The list followed a partially scrolled field and closed once the field left the viewport. Scrolling back did not reopen it. The page handle measured 375.53/600 for 600/958.64 visible. The list measured 350 units for seven rows, with 200 visible and a 114.29/200 handle (4/7).
- At 960 x 540, both captions and all seven labels reported size 20 and no overflow. Wheel events over an item moved the list from 1 to 0.667 to 0, showing None, while the page stayed at 1. A second click closed the list, another reopened it and Escape left the window open. The final run recorded no errors and two unrelated startup warnings (fresh world index and an example liquid without an effect).

## Follow-up verification, 2026-12-21 UTC

The editable Admin row was not covered by the earlier read-only menu check. A real IP-direct host/member session exposed a second alignment defect after changing a setting: the ordinary setting row inserted an empty flexible label before its reset button, so the control root stayed narrow and centered. `WithSettingAction` now records the action on the row, removes that spacer, and lets the first control take the remaining row width in both window and panel surfaces. Paired numeric settings keep their reserved action slot.

On the 0.1.0 development build `0.1.0+038bed496532390093869cd5f6995ad4c5121bc9-dirty` (54 deployed files verified), a 1280 x 770, 120 DPI background window was reviewed in an IP-direct pair. The native dropdown opened on the first pointer click and closed on a second click to the same field. Selecting `Anyone` placed the dropdown against the row's trailing edge beside `Reset`, and the member read the same value. Clicking `Reset` restored `Disabled` on both clients and the dropdown stayed at the trailing edge. The UI actions used Acceptance's in-process VirtualInput; screen captures used the window-capture tool without foreground activation. The focused host-rule tests passed 16/16, and the live world-speed-permission and player-recovery-and-wake cases both passed. This follow-up entered an in-world shared session only to expose the host-authorized editable controls; it does not expand the original gameplay scope.

## Wheel and current-build follow-up, 2026-12-21 UTC

On artifact `0.1.0+206a7b204710ba8c5f08c158c6d0f7e845338d03-dirty`, both isolated game installs matched all 58 deployed files. Acceptance VirtualInput stages a one-frame `UnityEngine.Input.mouseScrollDelta` answer; the native TMP dropdown and ScrollRect consume it without activating or foregrounding a game window. At 1280 x 770 and 120 DPI, the log list showed Trace, Debug, Information and Warning; one wheel step advanced it to Debug through Error, and another showed Information, Warning, Error and the complete Critical row. Critical could be selected and was then restored to Information. Captures:

- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/log-dropdown-current-open.png`
- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/log-dropdown-wheel-current-1.png`
- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/log-dropdown-wheel-current-bottom.png`
- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/log-level-critical-current.png`
- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/log-level-information-restored.png`

The same native wheel moved the full Admin settings viewport to its last row. The manual world-speed dropdown opened with `disabled` as its default, accepted `Host only`, and was returned to `disabled`; its changed-setting counter returned to zero. Captures:

- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/world-speed-host-only-selected.png`
- `../../.acceptance/cuo-scrollwheel-20261221-01/frames/world-speed-disabled-restored.png`

The shared in-world Acceptance batch passed `world-speed-permission`, `player-recovery-and-wake`, and `riding-hud-stop` (3/3, 109.6 s). Focused dropdown pin tests passed 8/8. Sandbox logs also contained unrelated Steam/sample-content startup warnings and a guest item-custody mismatch; these remain tracked separately from the UI result.

## Shared layout follow-up · 2026-12-25

The common row reconciliation, roster, host controls and passive notice
rules changed after the original seven-page review. Reuse the existing
dropdown, wheel, keyboard and small-window evidence. For this pass, join
two clients to one world and use the installed sample layout. One player
reads the Chinese tabs, the other reads the English tabs. Follow Home,
Players, Network, Admin, Worlds, Preferences and Mods in order. Check the
visible task, the role's controls, readable text and the active tab after
each switch. Return to the first task and close the window. Read both
clients' frames, keeping the distinction between passive notices and
explicit window content. Test profile changes must stay in the isolated
client profiles. No desktop input or edits to installed preferences.

### Connection details on Home and Network

At `28815a253` both clients reached all seven pages, returned Home and
closed the window. In the guest's Home frame a red Steam warning preceded
a healthy direct session. Both pages repeated the role on Home, and both
Network pages called the local listen preference an address. A player
checking who is hosting or telling a friend which port to use needs the
current session, even after changing how they connect.

Show the selected transport before joining and the live one while connected.
Keep Steam status and lobby actions on the Steam path. Show role once and
the owner separately, keep the direct leave and player actions accessible.
Network shows the actual bound port on the host and the port dialled by
the guest, which may legitimately differ across port forwarding. Omit
endpoint addresses and never substitute a saved preference for a live port.
After leaving, return to the selected connection form. Verify the port
lifecycle in the transport tests and run the same bilingual journey on a
non-default port. Check both clients' visible labels and the exit to play.

The transport now records the bound or dialled port when the link starts
and clears it on disconnect. Home and Network use the selected form only
while idle. Focused UI, IP, router and localization tests passed 740/740.
The solution built without warnings or errors and the formatter requested
no changes. The live check below uses the signed build and a non-default
port.

### Bilingual live result

Game `27388784`, signed build `0.1.0+290992148c558fee5202890426784a393c4abf54`,
54 deployment files verified and 367 verified patch targets on each client.
`online-window-review` passed at 1280 × 770. Shared setup took 29.3 s and
the case took 9.9 s. Both clients recorded zero warnings and errors during
the case. Outside the case, the host logged one warning, the guest two and
neither logged errors.

In `.acceptance/ui-delivery-20261224-2059z/ports/frames`, matched host and
guest frames 054 show the role once, the owner and the direct actions without
a Steam alert. Frame 055 shows the roster. In frame 057 the host sees Listening port in English
and the guest sees Host port in Chinese. Both show 27847. Frames
058, 059, 061 and 063 show editable versus read-only rules, world ownership,
local preferences and the sample Mod layout. The active tab stays distinct
and all tab captions fit. Frame 064 returns Home and 066 shows play resumed.
This checks visible content at this size and the switch, return and close
paths. It does not claim that every scrolled row fits at every resolution.
The global text overflow counter also includes off-viewport rows, so it
was not used as a substitute for reviewing the frames.
