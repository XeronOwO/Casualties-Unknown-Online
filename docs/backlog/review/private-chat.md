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
deletion, paste and undo at text-element boundaries. Check the
overlay with three live clients: complete a name, confirm Chinese text with
IME, check labels, fading and scrollback, and try sending after a disconnect.
Check pointer hit areas and focus after scaling and closing the overlay.
