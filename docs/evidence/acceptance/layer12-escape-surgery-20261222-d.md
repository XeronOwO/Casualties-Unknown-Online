# Acceptance record — Layer 12 escape and surgery

- Ticket — [`direct-journey.md`](../../backlog/in-progress/direct-journey.md), reports 19–20.
- Batch — `continuation-layer12-sandbox-20261222-d`, focused `last-layer-gate` case.
- Runs — 2026-12-22 14:00:23–14:02:39 UTC and 14:22:39–14:24:52 UTC. Each used a fresh local IP-direct sandbox pair, new run and separate saves.
- Game identity — the acceptance report says `unknown`; the installed app manifest has build ID `27388784`.
- Deployed plugin — `0.1.0+049f7475592e73258cab471a0cb9bd3632beb023`. Both clients verified the Game Adapter patches during setup.
- Case verdict — **pass on both fresh pairs** in 63.4 and 59.9 seconds. The first case window recorded 7 warnings per client. The repeat recorded 6 host and 7 member warnings. Both runs had 0 case errors on either client.

The separate startup log window records `SteamAPI.InitEx failed` because the
IP-direct sandbox clients ran offline, as required by the local acceptance
setup. Each focused case's host and member error counts were zero.

| Check | Class | Verdict | Reading |
|---|---|---|---|
| Layer 12 dialogue and attack gate | machine | **pass** | Both clients entered the ending lab, completed the native dialogue gate and opened the unchipped attack gate. |
| Escape state follows the member start | machine | **pass** | The member began the native escape sequence. The host later reported `escape=true` after the replicated story decision. |
| Cargo extraction | machine | **pass** | The member's cargo reached stage 2, was no longer held, and `cargo=false`. Recorded extraction targets were x=986.16 and x=991.77. |
| Clamps and hoses | machine | **pass** | All four clamps opened and both hoses attached during the guest's surgery. |
| Guest surgery completion | machine | **pass** | The guest's surgery reached stage -1, cleared its timer, and unlocked its surgery door. The host's door remained locked and its timer stayed off. |

The game report's `unknown` build field is preserved above. The run's app
manifest build ID and installed managed assembly matched the local
`27388784` release reference. Host and member log roots are separate Sandboxie
drive views. Raw report and timeline evidence remains in the ignored local
directories `.acceptance/continuation-layer12-sandbox-20261222-d/output-sandbox-3/`
and `.acceptance/continuation-layer12-sandbox-20261222-d/output-sandbox-4/`.

The first attempt used the Steam1 sandbox overlay as if it were a full
installation. Its `CasualtiesUnknown_Data` overlay contained only 14 of 157
base files, so Unity exited before BepInEx loaded. The task-local copy was
rebuilt from the installed game data and the pair then reached both endpoints.
The installed game files were read only; no installed files were changed.

This is paired runtime evidence for one local IP-direct setup. It does not
finish report 20. The case drives the native escape path, but it does not
independently stage the original researcher-fall hit or assert the two clients'
health, alarm-light, music, camera-focus and jump states. Steam sessions and
remote-network play remain unverified.
