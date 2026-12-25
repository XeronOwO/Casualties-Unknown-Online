# Complete bilingual Mod author documentation

- Status: Done
- Priority: High
- Category: Documentation / Mod author onboarding
- Scope (2026-12-18): Provide complete English and Chinese versions of every guide and reference a mod author needs to build on CUO.
- Related: `../../AGENTS.md`, `../../en/README.md`, `../../zh/README.md`, `mod-author-experience-expansion-goal.md`

## Scope

Make the full human reading path for someone building a Mod against CUO available in English and Chinese. Include onboarding, task guides, API references and the internals pages those guides rely on to explain lifecycle, authority, networking, state, content binding and game integration. Do not translate agent instructions, local machine setup records, raw acceptance records or maintainer-only process evidence as a side effect; first determine whether a linked page is genuinely needed by a Mod author.

## Work

1. Walk the links from both language entry pages through the first-Mod guide, how-to pages, API reference and relevant internals. Inventory every destination outside the paired human-document trees and decide whether to pair, replace with a better author-facing page, or remove the unnecessary link.
2. Keep the same relative page set in `docs/en/` and `docs/zh/`. Pair any new, moved, renamed or removed author-facing page in the same change.
3. Write the Chinese copy for Chinese readers in clear natural language; explain technical identifiers where they first matter. Do not translate mechanically or invent terms.
4. Keep runnable examples, limitations, safety/authority rules, troubleshooting and related-reading links equivalent in both languages. Ensure every link resolves to a Git-tracked page or source example.
5. Update the language alignment, document census and section indexes as required by the documentation rules. Keep process history out of the reader guides.
6. Review the rendered reading order from the perspective of a new Mod author, not just the pairing gate.

## Done when

- Every page in the Mod author reading path exists in both languages, has matching information and points only to valid tracked material.
- Relevant links no longer send a Mod author into English-only maintainer or process pages when an author-facing explanation is needed.
- Bilingual alignment, link, census, size, terminology and documentation gates pass.
- Examples and API claims match the current source and tests; the wording is direct and understandable without agent-specific jargon.

## Verification

- The English and Chinese Mod-author trees have the same page set; the capability map and updated save-data guidance are paired.
- `DocumentationTreeGateTests`, `DocumentCensusGateTests` and `DocumentSizeGateTests` pass: 24/24, including pair alignment, relative links, page shape, census reachability and size constraints.
- The full solution test run passed: 888/888 normative gates and 7,813/7,813 functional tests.
- `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore` passed after normalizing edited documentation to the repository line-ending convention.

## Starter and public reference check · 2026-12-25

The 47 English and 47 Chinese paths match. The 66 paired example blocks
have the same count on each page. Executable snippets differ in translated
labels, comments and path placeholders. The starter compiled with and
without its BepInEx shell on revision `4b0f47626`. Both offline checks
returned success and empty diagnostics. The API export listed 166 types,
including world and item persistence. The sample ZIP held one plugin
whose bytes matched the shell build.

The guide now distinguishes the generated holder command from the
repository's sample slash commands. It shows how to read custody success,
which references the shell needs, and how development deployment and
verification affect an installation. The API and policy pages use the
same distinction between public services, loader dependencies and a
declared binding to game code.

The [log export example](../../en/reference/logs.md#share-network-measurements)
in `bb03c88b0` brought the count from 65 to 66 on both sides. Each page
pair has matching block counts and language tags. The PowerShell export
command is identical in both guides. The tool test covered plain and
compressed logs, time selection, peer numbering and existing files.
