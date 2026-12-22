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

The two `049f7475` runs above cover the native escape and surgery path. Their
case did not stage the original researcher hit or read the two clients'
health, alarm-light, music, camera-focus and jump states. The clean-commit
run below supplies that missing report-20 evidence.

## Report 20 — paired researcher hit and escape response

- Run — `.acceptance/continuation-layer12-sandbox-20261222-d/output-sandbox-16/`, fresh local IP-direct pair, 2026-12-22 17:48:58–17:51:07 UTC.
- Artifact — `0.1.0+c2eae59c6b70502930bdb2e3507f346885fd03ce`. The acceptance report records game build `unknown`. Both client logs show this exact plugin build and `Game Adapter patches installed and verified (366 targets)`.
- Result — `last-layer-gate` passed in 83.0 seconds, with 6 host and 7 member warnings and 0 case errors. The report lists 1 host and 2 member warnings outside the case window. Both raw startup logs also contain the expected offline `SteamAPI.InitEx` / `Failed to initialize Steam!` messages outside the case window.

| Check | Class | Verdict | Reading |
|---|---|---|---|
| Native researcher hit and immediate health | machine | **pass** | The guest's native shot targeted `Scientist`. Health before and after that game-thread call matched. Both clients then reported `scientistShot=true`, `escape=true`, and phase `Escaping`. Both bodies were alive and conscious with brain health, consciousness and blood volume at 100 in the immediate post-hit reads. |
| Dark alarm, soundtrack and focus | machine | **pass** | Both clients entered the dark alarm phase with `escapenew1` playing and focus 100. The host read 24 black lights and the guest 16 black lights during transition. |
| Red alarm | machine + visual | **pass** | Both clients later read all 46 of 46 lights red, `escape=true`, phase `Escaping`, `escapenew1` playing and focus 100. The guest's later consciousness read was 99.88 while alive and conscious. |
| Native jump and remote view | machine + visual | **pass** | The host took off at Y 4.724 with vertical velocity 8.017 and its peer saw the clone at Y 4.654. The guest took off at Y 4.949 with vertical velocity 5.686 and its peer saw the clone at Y 4.949. |
| Surgery follow-through | machine | **pass** | The guest extracted cargo, attached both hoses and unlocked its door. The host's surgery door remained locked and its timer stayed off. |
| Alarm-scene capture | visual | **pass** | The host frame `row20-frames/host-061.png` and guest frame `row20-frames/guest-062.png` show the two client views during the red-alarm scene. The one-second capture interval does not isolate the instant of the scientist's fall. |

This closes report 20 for the tested fresh local IP-direct pair. The report's
game-build field remains `unknown`. Steam sessions and remote-network play
remain unverified. Rows 21–22 remain open.
