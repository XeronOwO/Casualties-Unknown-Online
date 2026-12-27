# Desolate difficulty tooltip

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Historical feedback

## Design

[Settings](../../design/game/ui-and-settings.md) in `docs/design/game/ui-and-settings.md`.

## Expected outcome

Check the current preset and its hover text against the
[additional difficulty options](../done/retail-difficulty-options.md).
The earlier observation does not establish whether an explanation is missing
in the current build.

A player hovering over Desolate can tell which extra challenges to expect
before starting a run. Preserve the entire native tooltip as resolved by the
game, including formatting and third-party translations. If the preset enables
all the legacy difficulty factors, append a bright red notice explaining that
effect and directing players to the relevant section at the bottom of Custom
for the individual settings. Use the current CUO language for the addition.
Language packs can have arbitrary filenames. Never infer the language of the
notice from a pack name or from its text.

## Run sheet

The game ties preset help to `UITooltip.localeDesc` and resolves the
description in `UITooltip.Start`. Use that stable key on the first tip
the game actually hits. Preserve the resolved name and description
and append the CUO translation at display time. Other presets, menu
labels, language files and user selections must stay untouched.

- [x] Check the live preset, the list of options it enables, the Custom section and the current tooltip. Record what is already covered and address any gap.
- [x] Test built-in and arbitrarily named third-party packs with both CUO languages, including mismatched languages. Verify the original text and formatting survive intact.
- [x] Change CUO language, re-hover and switch presets. Verify a single readable bright red addition, the correct destination, no leakage to other presets and unchanged difficulty settings.

## Result

On build `27388784`, `RunChallenges.Register` sets all seven rows
only for Desolate. The native English and Chinese descriptions did
not mention them. The last Custom group contains the cannon cue,
trap cover, fog, last stand, amputation, antivenom and cactus rules.
The group title follows the menu and can differ from the language
of the notice. Directing players to the last group works in both.

The first three language tests failed on the missing notice. The
implementation checks the native description key on the first hit,
appends one bright red line to the resolved text and reuses it only
while both strings match. It never rewrites the language dictionary
or the tooltip component. `RunChallengeTests` covered all six preset
keys, repeated reads and language changes. All 923 focused checks
passed and the solution built cleanly.

Run `desolate-hover` on a fresh pair with capture enabled. Both
clients verified 376 patch targets on
`0.1.0+708f1d6bab8a26900c09c6c91ed13492c54fda37-dirty`.
The installed adapter, runtime and plugin SHA-256 prefixes were
`3E62775D568B`, `C7CCEBBAACF8` and `518079D7A05D`. The guest
opened the native menu before connecting. The host remained idle.
In memory, the game resolved its English and Chinese entries and
an arbitrary rich-text pack (185, 66 and 52 source characters).
Each retained the exact title, description, line breaks and styling
with both CUO languages. Pointer hovers rendered 23 bright red
glyphs on one line in Chinese and 87 on two lines in English, all
within the 1280 by 770 view. Alternating with Tough cleared the
addition. All seven toggles in the final group followed the active
preset. The test uses a synthetic third-party entry and does not
alter installed language files. No warnings or errors were logged
during the case. The first probe had compared a live heading with
a replaced test table. Reading the rendered heading and counting
the actual rows removed that dependency.
