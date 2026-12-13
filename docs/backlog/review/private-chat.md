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

Run `two-member-private-chat` with three clients. The machine checks cover
completion from a partial ID, `/tell` and `/w` in opposite directions, one
copy per participant and closing on empty Enter. All three clients must see
the public control. Only its author can recall it. Neither private marker
may appear in input recall or in the host's transcript or recent chat.
The report records counts, direction and input checks.

Check the overlay visually with three live clients. Complete a name, confirm Chinese text with
IME, check labels, fading and scrollback, and try sending after a disconnect.
Check pointer hit areas and focus after scaling and closing the overlay.
