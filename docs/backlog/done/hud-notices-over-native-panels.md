# Keep passive notices clear of native tasks

- Status: Done
- Priority: Medium
- Source: Systematic player UI review, owned craft run on 2026-12-25 local time.

## Observed

In the 1280×770 capture, the message about starting supplies covers the
text of a lower row of the recipe browser while the player compares materials.
The selected recipe stays usable but a different result is obscured. Local
evidence is in the crafting acceptance run, free-hands host frames 048 and
051.

## Scope and verification

Trace the shared presentation path across native panels. Distinguish a
passive notice, an explicit request to use chat and a prompt the player
must act on. Preserve a way to find missed information, verify entry,
continued use, close and return, and exercise affected surfaces with the
game's own controls.

## Interaction decision · 2026-12-25 local time

A player who opens a recipe, wound treatment, a container or a menu needs
to read and act on its controls without an unsolicited line hiding them.
Someone who explicitly opens chat wants to read the transcript or send a
message. The starting grant, chat and command replies share the same closed
notification strip. A second location would cover a different part of the
task. Dropping reports would lose information.

Keep the existing history and age clock. Use the same native coverage fact
as world markers for the crafting, injury, trade, gun, customization,
container, radial, liquid, minigame, native console and pause surfaces.
Also defer the closed strip under the Online window, quick actions and
player context menu. A valid notice can resume for the rest of its usual
eight-second hold and five-second fade. An expired notice remains in chat
history through Return or slash, without a burst of old messages. Explicit
chat keeps its own input and close path. No change to prompts, gameplay
timers, failure handling, chat delivery, the network HUD or controls.

Check closed notices on either side of a native task, craft to injuries,
opening and closing chat and the history after the native task. Verify the
shared gates and read actual frames. The reproduction and the sibling
control are described by [the command overlay](../../design/surfaces/command-overlay.md)
and [UI settings](../../design/game/ui-and-settings.md).

## Outcome

- The adapter now exposes the game's shared panel coverage to the surface
  coordinator. The coordinator combines that fact with native keyboard
  ownership. The overlay checks that value and the Online window, player
  menu and quick panel on the passive draw path only. The editor, explicit
  prompts and the timed history retain their existing behavior.
- The focused run passed 120 tests for keyboard and pointer ownership,
  adapter ports, notice timing, explicit input and the ambient HUD.
- The owned two-client `notice-visibility` case passed in 5.1 seconds after
  setup. Both clients loaded `0.1.0+8e6c84bd2-dirty`, verified 367 targets,
  and used Game Adapter SHA-256
  `1523F5D0BA37F5EFF2CFAE508A72F3F9326649D115BADD6A92F6532DA0DEB436`.
  The same help reply remained in the three-line history and two-line
  recent list on the host throughout the transitions.
- Host frames 062, 064, 065, 067, 069 and 071 show the receipt and reply
  in play, a clear lower recipe list, unobstructed injury controls, both
  notices back in play, the full chat with suggestions and a normal return.
  The native layer title briefly fades at center on world entry. It comes
  from the game's world generation and does not use the CUO message strip.
  Other covered screens share the native predicate and were checked in
  code. No claim of a separate live capture for each is made.
