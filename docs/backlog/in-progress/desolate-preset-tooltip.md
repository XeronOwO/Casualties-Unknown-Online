# Desolate difficulty tooltip

- Status: In progress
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

- [ ] Check the live preset, the list of options it enables, the Custom section and the current tooltip. Record what is already covered and address any gap.
- [ ] Test built-in and arbitrarily named third-party packs with both CUO languages, including mismatched languages. Verify the original text and formatting survive intact.
- [ ] Change CUO language, re-hover and switch presets. Verify a single readable bright red addition, the correct destination, no leakage to other presets and unchanged difficulty settings.
