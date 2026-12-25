# Cross-player use by drag: the gesture has to announce itself (highlight, label, cue sound)

- Status: Done (2026-11-08) — every row is read: rows 1-5 and 7 on live sessions (batch `20261108-p`,
  `0.1.0+9869d734`), and row 6 (a member with no display name) pinned by `CueDisplayNameFallbackGateTests`.
- Priority: Medium
- Category: Player interaction / cross-player item use / feedback and discoverability
- Source: the user's 2026-10-06 message, reviewing the landed cross-player use-by-drag gesture.

## The finding

The gesture worked and showed nothing: no code highlighted the remote player, changed the cursor or played a sound for it;
eligibility (`LocalUseItemEligibility`: wearables, known food, injectable and IV medicine, drinkable medicine, topicals, limb
tools, containers whose liquids are all known) was invisible until the release worked or did nothing; and a refusal was a
log line only, so a player who was never told about the gesture saw a held item and no reason to drag it onto a teammate.

## What landed

The drag now announces itself when it is over an eligible target: the teammate's display highlights, the cue label names the
teammate (`cue.use_on` with the Online UI's own `DisplayName`), and a cue sound plays when the cross-player drag becomes
possible. It hides on release and on an ineligible item. Both display-name fallbacks (`OnlineUiContext.DisplayName`,
`OnlineUiHost.DisplayName`) carry `player-{id}`, which is what row 6's gate pins.

## Where it lives

`src/CasualtiesUnknownOnline.GameAdapter/CrossPlayerDragUse.cs`,
`src/CasualtiesUnknownOnline.GameAdapter/Patches/PlayerCameraDragUsePatch.cs`,
`src/CasualtiesUnknownOnline.GameAdapter/LocalUseItemEligibility.cs`; the sibling ruling on where the release counts and who
it picks is `done/cross-player-drag-use-model-bounds.md`.

## Verification

See the [item use analysis](../../evidence/selfchecks/items/cross-player-item-use-selfcheck.md). The row-by-row detail this ticket used to carry is
its git history (`git log --follow -p`).

## Verification by build

- **2026-11-08, build `9869d734`**. Open one teammate's backpack with another teammate at the same position. Both the displayed target and the actual release selected the owner of the open view. Automatic opening was outside this check.
