# Acceptance record — Layer 12 researcher and subject dialogue

- Ticket — [`direct-journey.md`](../../backlog/in-progress/direct-journey.md), report 19.
- Batch — `continuation-layer12-speaker-20261222-c`, focused `last-layer-gate` case.
- Run — 2026-12-22 12:41:11–12:43:05 UTC, one local IP-direct host and one sandbox guest, fresh run and saves.
- Game build — `27388784`.
- Deployed plugin — `0.1.0+049f7475592e73258cab471a0cb9bd3632beb023`. Both clients verified the 366-target Game Adapter patch set in the run setup.
- Report-19 verdict — **pass for this local pair**. The enclosing case later failed in a separate cargo-surgery pointer interaction.

| Check | Class | Verdict | Reading |
|---|---|---|---|
| Each view identifies the actual scientist and local subject Talkers | machine | **pass** | Both probes distinguished `lab.scientistTalker` from `PlayerCamera.main.body.talker`; both had active lines. |
| Researcher and subject lines stay distinct | machine | **pass** | The scientist line began `...Greetings, #82260...` on the host and `...Greetings, #92432...` on the member. Each local subject had the separate thought line beginning `(I'll comply for now...`. The IDs differ because the native scene substitutes each client's local `WoundView.cInfo[2]`. |
| Both lines render in each view | visual + machine | **pass** | Native TextMeshPro text was non-empty and active on both clients. Captures `host-065.png`, `host-066.png`, `guest-065.png` and `guest-066.png` show the scientist bubble by the researcher and the subject thought above the player. |
| Player speech reaches the peer clone | machine | **pass** | The host log records a player-bubble broadcast and replay on the member clone. The member log records a player-bubble report and replay on the host clone. |

The report-19 probe was taken at 12:42:11 UTC. The host and member readings
both showed active and distinct speaker lines and non-empty rendered text.
The host case window contained 6 warnings and 0 errors. The member case window
contained 7 warnings and 0 errors.

The enclosing `last-layer-gate` case later failed at the guest's cargo-drag
step. The probe reported that cargo remained held and the release did not
extract it. That later interaction is outside report 19 and remains open under
the story and surgery acceptance work. This record covers one local IP-direct
pair only. Steam sessions, remote-network play, and other story states remain
unverified.

Raw frame and timeline evidence remains in the ignored local directory
`.acceptance/continuation-layer12-speaker-20261222-c/`. Host and member BepInEx
logs were inspected at their separate installed log roots.
