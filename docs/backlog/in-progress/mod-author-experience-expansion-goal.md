# Mod author experience expansion

- Status: In progress
- Priority: High
- Category: Mod platform / player-facing UI / documentation
- Source: Owner request (2026-12-18)
- Related: `../review/online-ui-ergonomics.md`, `../review/mod-api-foundation.md`, `../done/bilingual-mod-author-documentation.md`

## Goal

Make CUO easier to understand and build on: the Online UI should behave like a player expects, the public Mod API should provide dependable building blocks for substantial extensions, and the complete Mod author reading path should be available in clear Chinese and English.

## Work items

- [Online UI ergonomics](../review/online-ui-ergonomics.md): replace confusing control behavior with a consistent interaction model and review the whole surface.
- [Mod API foundation](../review/mod-api-foundation.md): map the capabilities extensions need to the current contracts, then implement the missing framework-level contracts without implementing another Mod.
- [Bilingual Mod author documentation](../done/bilingual-mod-author-documentation.md): audit every Mod author entry path, pair the required pages and keep the two versions accurate as the API changes.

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
