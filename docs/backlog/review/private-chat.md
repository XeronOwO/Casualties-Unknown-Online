# Private chat

- Priority: Medium
- Status: Review

## Design

See [docs/design/mechanics/console.md](../../design/mechanics/console.md).
Private messages name one peer. The host relays plaintext but the line is
visible only in the two participants' transcripts, never in input recall.

## Verification

`PrivateChatTests`, `ChatSubmissionTests` and `ConsoleHistoryTests` exercise
three simulated nodes, name completion, failed sends, draft recovery, malformed
frames and history isolation. `ConsoleUnicodeInputTests` covers selection,
deletion, paste and undo at text-element boundaries.

`two-member-private-chat` passed with three offline clients in `team-route-20261214-c` on 2026-12-14,
game `26666273`, CUO `0.1.0+5fde2765bc5e1ac655928feae652e7ed55542ff1`. Partial ID completion,
`/tell` and `/w` in opposite directions, Chinese text and empty Enter close passed.
Each participant had one labelled copy, with zero private lines in recall. The host had zero
transcript and recent matches. All three saw the public control once and only the author recalled it.
The case took 42.4 s including 2.5 s setup. The report counted warnings/errors of 3/0 for the host
and 0/0 for the first guest. It did not count the second guest's log separately.

Check the overlay visually with three live clients. Complete a name, confirm Chinese text with
IME, check labels, fading and scrollback, and try sending after a disconnect.
Check pointer hit areas and focus after scaling and closing the overlay.
