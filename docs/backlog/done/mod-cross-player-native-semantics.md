# Cross-player semantics from the game's own data

- Status: Done — all three Part B rows are measured on batch `20261107-o` (`0.1.0+3005409c`).
- Priority: High
- Category: Mod platform / remote medical / architecture
- Parent: `docs/backlog/done/mod-content-ceiling.md` (Part 2, stage 2)
- Source: the 2026-09-25 mod-ceiling inventory (Part 2), promoted 2026-10-07 and cut as its own deliverable on
  2026-10-08.

## Why it existed

Every "use this on another player" chain was a hand-written allowlist of vanilla ids plus copied effect formulas. The
injection chain was the worst case: `RemoteMedicineCatalog` carried 15 container ids with a per-item millilitre amount, 25
liquids with per-millilitre coefficients and timed durations, and a `water` inert list, transcribed from
`WaterContainerItem.Inject`, `Item.cs`'s per-item `useLimbAction` lambdas and `Liquids.cs`'s `onHealthUse` bodies. The
ticket replaced that transcription with the game's own data: the item's own limb action decides what a use does, and the
affected side judges on its own picture (decision 184).

## What the rows measured

- A world release of the cream applies nothing and lands as a native drop; a release on the displayed backpack's use centre
  casts `RadialCenter` and returns the item (no dose, no drop).
- The medical-view release measures the dose and the patient's own client applies it: the host logged the measured volume
  from the item's own limb action and the patient logged the local body receiving the topical stack, with the treated
  limb's `disinfectionTime` moving by the relief cream's own marker.
- A third peer stayed on the ordinary sync and applied both the patient's limb state and the operator's item change with no
  error or misdirected use.

## Where it lives

`docs/decisions/active.md` (184), `docs/en/reference/mod-api.md`, `docs/en/reference/modification-policy.md`, and the
sibling tickets under `done/` (`remote-medical-stage-1-injection-session`, `mod-crafting-quality-labels`,
`mod-content-kind-with-no-provider`). See the related analyses in
`docs/evidence/selfchecks/players/cross-player-native-drink-semantics-selfcheck.md`,
`docs/evidence/selfchecks/players/cross-player-native-topical-semantics-selfcheck.md`,
`docs/evidence/selfchecks/players/cross-player-native-wear-semantics-selfcheck.md`,
`docs/evidence/selfchecks/players/cross-player-solid-food-semantics-selfcheck.md`. The per-part detail this ticket used to
carry is in its git history (`git log --follow -p`).

## Verification by build

- **2026-11-07, build `3005409c`**. A world release dropped the carrier without applying a dose. Two remote cream releases measured 10.00 ml, with disinfection rising from zero to 299.54 and 299.593. The third peer received ordinary character updates. An empty granted container was a separate finding.
