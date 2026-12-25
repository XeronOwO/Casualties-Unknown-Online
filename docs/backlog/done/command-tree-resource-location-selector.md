# Command tree, resource-location completion, and selector filters

- Status: Done
- Priority: Medium
- Category: Tooling / UI / Mod API

Landed the second console completion slice:

- Added `CommandArgumentKind.ResourceLocation` and a `ConsoleCommandTree` /
  `CommandNode` model that drives argument-position completion.
- Added `ConsoleResourceLocationCatalog` for namespaced completion candidates
  (`cuo:player`, `cuo:bandage`, ...); mods can declare `ResourceLocation`
  arguments and receive them through the existing Abstractions console API.
  *(Superseded: the phase-18 `cuo:` placeholder vocabulary and its static
  catalog were replaced by the canonical content-id vocabulary — `cu:player`,
  `cu:<item id>`, `<mod namespace>:<id>` — see
  [Namespaced ID system](../done/id-system-namespaced-ids.md) and
  `docs/evidence/selfchecks/tooling/content-id-selfcheck.md`.)*
- Extended selector resolution with bracketed filters: `type`, `name`,
  `distance` (including ranges), `limit`, and `sort` (nearest/furthest/random/
  arbitrary). Unknown keys and malformed selectors fail closed.
- Added bracket-aware selector completion (`@a[type=`, `@a[type=player`, ...)
  so the console can guide filter entry.
- No wire protocol change; selectors still resolve over the local player
  entity table.

Selfcheck: `docs/evidence/selfchecks/ui/command-console-selfcheck.md`.

## Selector rows on Steam build 27388784

`coop-parity-20261215-ah` used two boxed IP clients on `0.1.0+5d5075d30fed353c3cae8caa6673e61a7c18dd92`.
The four cases passed in 51.3 s including 27.1 s shared setup. `settings-page` took 5.0 / 0.6 s total / setup,
`console-completion` 5.8 / 0.5, `console-heal` 5.6 / 0.8 and `sample-mod` 5.9 / 0.8. Both clients logged zero
warnings and errors in each case window.

Frame 040 on both clients shows four sort choices above the prompt with the native buttons clear. Each
renderer returned Chinese descriptions for `nearest`, `furthest`, `random` and `arbitrary`. Both clients
accepted `nearest` then `]`, leaving `/data get @a[sort=nearest]`. Both IME anchors coincided with the
bottom of the input at y=584.78, with 14 pixels between the prompt and the native controls.

## Verification by build

- **2026-09-27, offline check on `a23a43b1`**. Checks included `ConsoleCommandTreeTests`, `CommandConsoleCompletionTests`, `ResourceLocationCatalogTests`, `ModContentResourceLocationSourceTests`, `VanillaItemResourceLocationSourceContractTests`. Cases — 5 passed.
