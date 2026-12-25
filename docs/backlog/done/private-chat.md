# Private chat

- Priority: Medium
- Status: Done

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

## Windows input and scale

The following checks used game `26666273` and an isolated offline client. Each window returned to
1280 by 720 before exit. In `coop-parity-20261215-i` on `0.1.0+cf5185b64386cf8f86a385d598c2fc4cc5d2da2e`,
the Pinyin window opened near the top at y=30 while the input row occupied y=674 to 706.
`coop-parity-20261215-j` on `0.1.0+8b2b969279492f4336c4bef24e9f493328d5144c` verified the candidate
at the bottom edge of the row (y=529.5 at 960 by 540). Space committed exactly one Chinese character. Clicks on either
side moved the caret to 0 and 1 and the candidate anchor from x=33 to 45. The game stayed on its
opening screen. On frame 118030 IMGUI closed the empty line and Update reopened it with the same key.

`coop-parity-20261215-k` on `0.1.0+748b3de2c44bd30e350508ff56c5d4010d7e8bda` verified Return to open,
Return to close at 75% scale, and restored input mode `Auto` with the game focused. Clicking the
Chinese description completed `/hel` to `/help`. Return printed help once and left an empty prompt.
Keypad Enter closed it. The game restored native input after both closes. No warnings or errors
occurred during the input checks. These manual checks did not exercise Steam sign-in.

On the same build `coop-parity-20261215-l` passed `console-completion` on two offline clients in
8.5 s including 1.1 s setup after 47.6 s shared setup. The IME anchors matched the actual row bottoms
at y=584.78 on both clients, with 14 px of clearance above native controls. Neither client logged
warnings or errors in that case.
