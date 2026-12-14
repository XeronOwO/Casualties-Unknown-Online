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

`console-completion` passed on two offline clients in `coop-parity-20261214-j`, game `26666273`,
CUO `0.1.0+9ec21dd0e40609121d48b9bfeda1c7142ed59e04`. At 1280 by 720 both prompts cleared the
craft and health controls by 14 px. The network readout ended 5.3 px before the launcher and the
depth label began 47.2 px after it. `host-052` shows the five bundled example commands in Chinese.
The descriptions matched the completion list. The case took 4.9 s including 0.6 s setup after
37.2 s shared setup. Both clients logged zero warnings and errors.

`coop-parity-20261214-l`, game `26666273`, CUO `0.1.0+597fbaaa73ba77189304eefe8eb66e3702f56f8d`,
passed `console-completion` in 8.8 s including 1.0 s setup after 46.4 s shared setup. Neither client
logged warnings or errors. Both prompts cleared the native buttons by 14 px. `host-059` shows the
three canonical access tokens alongside the Chinese labels used by Admin. Accepting the middle
choice inserted `/gamerule remote_backpack_access unconscious_or_dead` without executing it.

Check the overlay visually with three live clients. Complete a name, confirm Chinese text with
IME, check labels, fading and scrollback, and try sending after a disconnect.
Check pointer hit areas and focus after scaling and closing the overlay.
