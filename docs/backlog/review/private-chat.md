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

`coop-parity-20261214-p`, game `26666273`, CUO `0.1.0+aeae8bcce1cf6139f1adcd69c02ede3721d7a220`,
passed `two-member-private-chat` in 58.2 s including 1.6 s setup after 49.0 s shared setup.
Host, first and second guest logged 2/0, 0/0 and 16/0 warnings/errors. Frame 073 on all three
shows both addressed lines only on the guests. The first guest saw opacity 1 at 0.66 s,
0.742 at 9.29 s and 0 at 13.02 s. Frames 081 and 084 show the fade. Opening history retained
one copy. Up and Ctrl+Up recalled the public line and `/help` respectively. Both returned to
the draft at caret 2. A 24 px arrival moved the offset from 246 to 270 with one unread line.
Paging back cleared the count and preserved the caret. All three first placements were verified
and all three managed clients closed on exit.

`coop-parity-20261214-q` on the same build passed the chat case in 99.0 s including 1.5 s setup
after 53.2 s shared setup. Host and guests logged 1/0, 1/0 and 19/0 warnings/errors. The first
guest completed the other guest's configured display name. The recipient left before a new
`/msg` was submitted. The sender saw `console.chat.unavailable`, the draft and caret stayed in
place, and no echo, recall entry or public line appeared. The launcher reported a separate
host exit timeout during cleanup. A process check found no remaining game client.

Confirm Chinese text with IME.
Check pointer hit areas and focus after scaling and closing the overlay.
