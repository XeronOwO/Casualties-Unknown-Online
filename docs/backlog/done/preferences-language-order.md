# Language placement

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 5

## Design

[Localization](../../design/cross-cutting/localization.md) in `docs/design/cross-cutting/localization.md`.

## Expected outcome

Players changing the interface language should find it before the visual assistance options in Preferences.

## Player journey

Opening Preferences in an unfamiliar language should put the language
choice first, immediately above colour vision assistance. Switching
languages should leave the player on the same page, with all captions
updated and the active colour map intact. Verify the reverse trip and
check that using the colour map does not change the language.

## Run sheet

- [x] Place the language control above colour vision assistance in every presentation.
- [x] Verify order, navigation and immediate language changes with both settings intact.

## Delivery and evidence

The shared Preferences page now places language before colour vision,
log level and player colour. The note above it distinguishes local
settings from the marker colour teammates can see.

Run `world-palette` on a fresh Acceptance pair. Build
`0.1.0+4fedf7e66abab60aa955954619e5a3946d82ac8c-dirty` had SHA-256
prefixes Plugin `D927CC2F3623`, Runtime `D7F64EE752DB` and GameAdapter
`36A13DC9DBD1`. Each client verified 375 patch targets. The host chose
violet and the guest chose teal. At 1280 by 770 the dropdown centres
were at y 459 for language and y 364 for colour vision, measured from
the bottom on both clients. The guest chose Chinese and then English
in the native dropdown without leaving Preferences. Both section
headings and the selected palette caption matched each language.
Teal remained active through both switches and the host disabling
its own filter. Neither client logged a warning or error in the case.

The solution built cleanly and all 786 focused tests passed. The
changed C# files passed the format check. The shorter bilingual note
was corrected after the capture. The live observations cover the order
and behaviour of the controls.
