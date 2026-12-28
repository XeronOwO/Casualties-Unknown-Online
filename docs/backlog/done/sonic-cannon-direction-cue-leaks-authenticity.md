# Sonic cannon direction cues can reveal whether a sound is real

- Status: Done
- Priority: High
- Category: Accessibility / audio cues / player information
- Source: Owner feedback, 2026-12-27

## Player outcome

Direction guidance must not let a player distinguish an actual sonic cannon cue from a brain-injury hallucination merely by whether guidance is present. The preference and its explanation should describe the same behavior the player experiences.

## Scope

Trace every relevant source and presentation of sonic cannon direction guidance, including real and hallucinated cues, the setting that hides guidance, and its description in each supported CUO language. Determine where the observable difference originates, then make the experience consistent without suppressing or inventing the underlying gameplay cue.

Review the whole relevant signal path. A text-only correction is incomplete if markers, sounds, timing, or another visible effect still acts as an authenticity indicator. Conversely, do not remove unrelated injury effects or audio behavior.

## Player journeys

A listener hears a cannon during play. With guidance visible, a real cue and an injury-induced
cue should have the same kind of directional feedback. With guidance hidden, neither should
show it. Changing the option or hearing both close together must not reveal a source through
leftover indicators. Everyone in the run follows the host's challenge setting. Preserve the original sound,
injury effects and consequences of actual hit events in both modes.

## Run sheet

- [x] Trace where both cues start, what a listener sees or hears and when each effect ends.
- [x] Apply the same guidance choice to both paths and explain it in both languages.
- [x] Verify each source and preference, including transitions, then check the scope.

## Design

The current design reference is [docs/design/game/traps-and-events.md](../../design/game/traps-and-events.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

The old exception in [retail difficulty options](../done/retail-difficulty-options.md) made a lone
arrow conclusive evidence of an injury. The game plays the same non-spatial charge tone in
`SoundCannon.Update` and `Body.HandlePeriodicChecks`. Both call `PlayerCamera.WarnSoundCannon`.
The previous patch intercepted only the former. A third path replayed another player's nearby
charge as spatial audio with no arrow. That also identified the source.

Use the camera's shared warning for all three paths. Under ordinary settings it points for five
seconds at the cannon or the position chosen by the injury effect. With the challenge enabled
it is absent in all three cases. Keep the same non-spatial tone. A relay and local acquisition
of the same cannon must produce only one tone and one warning, in either order. Only local
acquisition starts a damage check. The challenge is set before play and replicated for the run.
A subsequent run reads its own setting. A hallucination stays local.

## Acceptance

1. Enumerate the real and hallucinated cue states and the information each can expose while the direction-guidance setting is on and off.
2. In every supported CUO language, the setting text accurately explains its effect and does not promise an exception that gives away cue authenticity.
3. Under the selected behavior, players receive no extra authenticity signal from direction guidance while the intended real and hallucinated audio/gameplay effects remain intact.
4. Add focused tests for the state matrix and inspect the actual player-facing presentation for representative real and hallucinated cues.

## Verification

Five regression cases failed before the change. All 448 focused tests passed after the
change. They check the shared camera rule with absent, enabled and disabled settings,
the two localized descriptions, the native injury and charge calls, duplicate suppression
and continued local charge resolution. The solution built without warnings or errors and
format verification passed for the changed C# projects' files. All 948 normative checks passed.

On build `0.1.0+fb4cb2c07b015db3c91f91b996dfd536741efb0d`, both direct IP clients loaded
377 targets. The two native menu tooltips described the same rule in Chinese and English.
With arrows visible each of the three sources gave one non-spatial tone and a five-second
indicator on both sides. With arrows hidden both clients still set five seconds for local
charges while direct calls and injuries set zero. The local call bypassed the small patched
setter, consistent with inlining. This build failed acceptance. Apply the rule where the
camera consumes the timer before drawing, then repeat the six cases on each side.

### Accepted on 2026-12-28

The full build, 448 focused tests, 948 normative checks and changed-file format check passed.
Deployment verified 58 files. Both direct IP clients loaded
`0.1.0+08a58d0bf558bec0720bb170062224e9f09375dc` and 377 patch targets. With the arrow
challenge as the only extra switch in Paradise, then with a fresh stock Paradise run, use
`cannon-guidance` on each side with `source=local`, `injury` and `relay`. The injury fixture
temporarily sets health and selects a native random roll in `Body.HandlePeriodicChecks`.
The real fixtures use the native charge and the live replay handler in both arrival orders.
The recipe restores the random state and injury fields and removes the fixture before firing.

| Listener | Hidden, all three sources | Visible, all three sources |
|---|---|---|
| Host | Nonpositive timer and zero opacity | 4.990–4.992 seconds left and positive opacity after one camera update |
| Guest | Nonpositive timer and zero opacity | 4.996–4.997 seconds left and positive opacity after one camera update |

All twelve calls set the initial five seconds and created exactly one charge source with
spatial blend zero. Neither arrival order refreshed the arrow or tone. Local acquisition
advanced the attack clock. A relay alone did not start it. Both clients used 90 degrees for
the staged cannon and 350.31 degrees for the injury roll. The host's mid-warning view showed
the red cue below the body for the injury and on the right for the real source. The live
renderer reported opacity 0.768 and 0.842 respectively. Neither cue appeared with guidance
hidden. The independent `challenge-live` checks agreed on both clients in both runs.

Both runs of the paired fixture logged eight host warnings and ten guest warnings apiece
for sample content, character reconciliation, stale traffic, custody or offline Steam.
Each guest also logged two Steam initialization errors. No cannon exception occurred.
These checks cover cue production and display, including a controlled replay handler call.
They do not measure speaker output or network latency. Blast damage and the other injury
rolls remain native. The previous exception and the spatial relay have both been removed.
