# Mod author experience expansion

- Status: Done
- Priority: High
- Category: Mod platform / player-facing UI / documentation
- Source: Owner request (2026-12-18)
- Related: `online-ui-ergonomics.md`, `mod-api-foundation.md`, `bilingual-mod-author-documentation.md`

## Goal

Make CUO easier to understand and build on: the Online UI should behave like a player expects, the public Mod API should provide dependable building blocks for substantial extensions, and the complete Mod author reading path should be available in clear Chinese and English.

## Work items

- [Online UI ergonomics](online-ui-ergonomics.md): verified the native settings controls, list input, fixed viewport and row layout in the game. Reviewed all seven tabs in both languages.
- [Mod API foundation](mod-api-foundation.md): added tested host-owned world and item data contracts and recorded the limits of native identity and lifecycle support. No separate Mod was implemented.
- [Bilingual Mod author documentation](bilingual-mod-author-documentation.md): paired the author guides, examples, references and supporting explanations, and checked their links against tracked files.

## Boundaries

- Work in the current CUO source tree and its checked-in documentation.
- Design public contracts from concrete extension needs, but do not port, rewrite or implement any separate Mod.
- Do not preserve unreleased public interfaces solely for compatibility; choose coherent contracts and update their callers, tests and documentation together.
- Keep machine-local details and temporary cleanup records out of project tickets and tracked product documentation.

## Done when

- The three linked tickets have been implemented and their stated verification has passed.
- The public Mod API has a documented, tested owner for each supported extension capability and does not require an extension to reproduce framework-owned authority, persistence or lifecycle plumbing.
- Every human-readable page in the Mod author reading path is available as a complete English/Chinese pair with working repository links.
- No player-facing UI claim is based on a successful build or a log line in place of a screenshot or interaction observation.
