# Command completion for the ID system: id/name search

- Status: Done
- Priority: Medium
- Category: Tooling / Console / Mod API
- Depends on: [Namespaced ID system](../done/id-system-namespaced-ids.md) — this ticket
  consumes its vocabulary and lands in the same cycle (bundled item).

## Delivered

Code-complete and verified; awaiting the final unified acceptance pass.

- `CommandConsoleService.SuggestResourceLocations` maps
  `IResourceLocationCatalog` entries to `CommandSuggestion(canonicalId, "kind ·
  displayName")`; the phase-18 static `ConsoleResourceLocationCatalog` is
  deleted.
- Matching: exact canonical id > canonical prefix > bare path prefix >
  display-name prefix, ordinal id tie-break, ≤20 results, empty prefix returns
  the first entries.
- Vanilla `cu:<item id>` entries carry the game-localised `ItemInfo.fullName`
  (`Item.cs:7096`); mod content entries carry the typed DTO display name.
- Selector vocabulary migrated `cuo:player` → `cu:player`
  (`CommandSelectorSuggestions`, `CommandSelectorFilter`).
- Evidence: `ResourceLocationCatalogTests`,
  `ModContentResourceLocationSourceTests`,
  `VanillaItemResourceLocationSourceContractTests`,
  `GameAdapterItemInjectionContractTests`, `CommandConsoleServiceTests`,
  `ModConsoleCommandTests`, `CommandSelectorResolverTests`.

## Goal

While the user is entering a `CommandArgumentKind.ResourceLocation` argument,
the console completes by canonical id, by bare content id, and by the
localized/common display name, and every accepted suggestion is the canonical
`namespace:path` id — never the raw input alias.

## Behavior contract

| Input typed after `/cmd ` | Suggestion text | Why |
|---|---|---|
| `fen` | `cu:fentanyl` | bare path prefix of a built-in item |
| `cu:fen` | `cu:fentanyl` | canonical id prefix |
| First two characters of the Chinese name for fentanyl | `cu:fentanyl` | Localized display-name prefix |
| `FEN` | `cu:fentanyl` | matching is case-insensitive; output is canonical lowercase |
| `mymod:sw` | `mymod:sword` | namespaced mod content |
| `sword` | `mymod:sword` | mod content display name / bare id |
| `cu:player` (exact) | `cu:player` first | exact canonical match outranks prefix matches |

Rules:

- The catalog owns matching and ranking; the console only maps
  `ResourceLocationEntry` → `CommandSuggestion` (text = canonical id,
  description = `<kind> · <display name>`).
- Ranking: exact canonical > canonical prefix > bare path prefix >
  display-name prefix, then ordinal id order; at most 20 suggestions.
- An empty prefix returns the first ≤20 entries in id order (Tab completion is
  still useful on an empty argument).
- Pinyin matching is explicitly out of scope (see `done/pinyin-search-mod.md`);
  the pinyin ticket will plug a matcher in front of this same catalog seam.

## Acceptance

| # | Scenario | Expected |
|---|---|---|
| 1 | `/cresource cu:` | suggestion `cu:player` present with a non-empty description |
| 2 | Catalog containing `cu:fentanyl` and its Simplified Chinese label | `Suggest` returns only `cu:fentanyl` for each of `fen`, `cu:fen`, `FEN` and the first two characters of the label |
| 3 | Catalog with a mod item `mymod:sword` / `Wooden Sword` | `Suggest("my")`, `Suggest("sword")`, `Suggest("mymod:sw")` return `mymod:sword` |
| 4 | Input alias never leaks | no suggestion text equals the raw display name or the bare path when a canonical id exists |
| 5 | Selector vocabulary | `@a[type=` suggests `@a[type=player` and `@a[type=cu:player`; resolver accepts `cu:player` |

## Verification

- `ResourceLocationCatalogTests` (matching/ranking/dedup/cap),
  `ModContentResourceLocationSourceTests` (canonical mod ids + display names),
  `CommandConsoleCompletionTests.ArgumentSuggestions_ResourceLocationKind_ReturnsCatalog`,
  `ModConsoleCommandTests.ModConsoleCommand_ResourceLocationCompletion_ReturnsCatalog`,
  `CommandSelectorSuggestionsTests`, `CommandSelectorFilterTests`/`CommandSelectorResolverTests`.
- Full build + test + format + normative gates; deployed-DLL hash verification.

## Verification by build

- **2026-09-27, offline check on `a23a43b1`**. Checks included `ModConsoleCommandTests`, `CommandConsoleCompletionTests`, `ResourceLocationCatalogTests`, `ModContentResourceLocationSourceTests`, `CommandSelectorSuggestionsTests`. Cases — 5 passed.
