# Sonic cannon direction cues can reveal whether a sound is real

- Status: Todo
- Priority: High
- Category: Accessibility / audio cues / player information
- Source: Owner feedback, 2026-12-27

## Player outcome

Direction guidance must not let a player distinguish an actual sonic cannon cue from a brain-injury hallucination merely by whether guidance is present. The preference and its explanation should describe the same behavior the player experiences.

## Scope

Trace every relevant source and presentation of sonic cannon direction guidance, including real and hallucinated cues, the setting that hides guidance, and its description in each supported CUO language. Determine where the observable difference originates, then make the experience consistent without suppressing or inventing the underlying gameplay cue.

Review the whole relevant signal path. A text-only correction is incomplete if markers, sounds, timing, or another visible effect still acts as an authenticity indicator. Conversely, do not remove unrelated injury effects or audio behavior.

## Design

The current design reference is [docs/design/game/traps-and-events.md](../../design/game/traps-and-events.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

## Acceptance

1. Enumerate the real and hallucinated cue states and the information each can expose while the direction-guidance setting is on and off.
2. In every supported CUO language, the setting text accurately explains its effect and does not promise an exception that gives away cue authenticity.
3. Under the selected behavior, players receive no extra authenticity signal from direction guidance while the intended real and hallucinated audio/gameplay effects remain intact.
4. Add focused tests for the state matrix and inspect the actual player-facing presentation for representative real and hallucinated cues.
