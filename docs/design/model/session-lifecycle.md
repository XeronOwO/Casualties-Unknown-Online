# Session lifecycle: from a lobby to a world

How a party comes together, plays, leaves and returns.

## What the player does

One player opens a lobby and starts a run; the others join the lobby and wait; when the host starts the run, everyone
enters the world together. Players leave and rejoin, save and continue a run, and finish a run. A player expects a
rejoined party to find the same world, the same items and the same progress.

## Rules and states

- Direct joins dial and negotiate on a worker. Join becomes Cancel while pending. Editing the
  destination or display name, leaving the page, switching transport or starting a different
  activity discards the pending socket. Only the game thread can accept the current result
  and publish the session. On failure the address remains editable for a retry.
- The direct transport knows when a socket has closed. While the roster waits for confirmation, the sender skips
  that link before encoding a frame or counting an attempt. Other members still receive each update. A new link
  is immediately eligible for handshake and entry repair. A lobby omission alone never suppresses delivery on
  a live link. Steam keeps its own refusal and recovery policy. Changing rooms clears pending drops and absence counts.

- **Closing a live room saves before disconnecting.** For both Steam and direct IP, `RunMenuReturnRequest` holds
  the host's disconnect while `SaveCutSeam` takes the menu-return save. A deferred save keeps the room alive.
  After the native menu request and run-end notification, disconnect once. A separate teardown cancels the
  callback. Leaving as a guest or closing a lobby outside a world does not request a host save. The
  `host-after-continue` case changes terrain *after* a manual save and checks the change on solo Continue and rejoin.
- The lobby is a membership: who is present, whose Steam identity, and which host rule set applies. Membership and the
  world are two different facts — joining the lobby does not place a body in the world, and re-entering a world is done
  from the running client, never by restarting it.
- Without a lobby role the receiver ignores late frames before dispatch and traffic accounting. A guest retrying
  inside the same lobby keeps its role and can still receive the handshake. See `SessionRole`, `PacketReceiver`
  and the [Steam reconnect reading](../../backlog/done/1.0-transport-handover-identity.md#steam-and-ip-on-build-27388784).
- **A guest ends its session only when the host is really gone.** A lobby member list is a SAMPLE: Steam fills it a moment after a join and can hand back a stale snapshot between two updates, so one reading that omits the host is not evidence of anything. The guest ends the session after `HostMissingChecks` consecutive readings agree (and an EMPTY list never counts), because ending it is irreversible — `SessionActive` re-arms only on `OnLobbyCreated`, so a false positive leaves the guest retrying handshakes into a session it already dropped while the host still holds the lobby (measured 2026-10-28: the guest logged "Host left the lobby — ending session" during a session whose host was running and whose start gate had already released).
- The run is the host's world. A member's character is restored by the client that can apply it, on a continue, from the
  stored keys the present peers claim.
- Solo play without a Steam account uses the configured IP name and local host peer for inventory and save
  claims. `CuoNetworkRouter` does not open a room or report Steam as initialized. Peer zero denotes no
  claimant; restoring a body as that peer would withhold its own carried items from the world ledger.
- **A host may open the room over the world it already continued.** The natural order — Continue, then host — is allowed:
  with no session there is nothing to re-key, and the world's archive was claimed in the same key space the session will
  use. `IpDirectActions.CanCreateHost` keeps the transport and Steam-session checks and, for a live world, asks
  `LobbySwitchGuard.CanCreateLobby` (the rule the Steam lobby create already applied to a solo player in a world); a
  sessioned world still refuses a second create, and a join still refuses while a world runs because a join re-keys the
  player's identity. `PreRunScriptLoadRunPatch` requires a CUO baseline before the native scene transition and
  passes an empty single-player save path. Reading 2026-11-17 (case `host-after-continue`): host
  `role=Host, inWorld=true, runId=2`, member `role=Guest, inWorld=true, runId=2`, host log `IP-direct hosting opened over
  the solo world that is already running.`; ticket
  [host-cannot-host-after-continue.md](../../backlog/done/host-cannot-host-after-continue.md).
- **The native menu owns the entry gate.** In retail `PreRunScript.cs:400-455`, Start, Continue and Tutorial all return when
  `startedLoading` is true. Start and Continue also show the native tutorial warning and return when
  `PlayerPrefs.GetInt("didbasiccourse") == 0`; Tutorial remains available. A refused host entry neither opens nor restores a
  CUO run, and a guest follows only when its own menu starts loading. See the [native refusal readings](../../evidence/verification.md#native-tutorial-refusal-and-run-entry).
- **The host registers owners before inviting them into a run.** Native generation can put challenge
  items in several inventories before the first scene report. The first checkpoint includes the host
  and all invited members. Targeted invitations and mid-generation handshakes register the joining
  owner after character handback. Repeated invitations preserve existing health and carry state.
- **An archived character keeps its challenge state.** The permanent addiction setting grants an
  item to a new character. A queued restore supplies the saved inventory and the component's
  permanent flag instead. This applies to a first-layer Continue as well as a later rejoin.
  Treatment results preserve the same flag independently of tolerance.
- **The host starts with the current choices in the game's own pre-run menu.** Retail `PreRunScript.cs:400-416`
  assigns `WorldGeneration.runSettings = runSettings;`. `GameAdapter/World/WorldParamsService.cs` captures the menu
  table for the host's world-start parameters, so members generate from the host's choices. A legacy `[Session] RunPreset`
  entry has no effect. For a scripted run, the separate acceptance driver chooses a preset in a live pre-run menu before
  asking the game to start; it does not write live world settings or configure the installed player plugin.
- **Acquiring a lobby leaves the current one first, for create and join alike.** `Runtime/Steam/LobbyLifecycle.cs`: "Steam
  requires a leave before a fresh create — a re-create without leaving strands the old lobby: the host's friends keep joining
  the dead lobby while the host is already in the new one (observed live: F8 re-create left the old lobby with a residual member
  and the guest could not connect)". Join uses the same explicit leave, because "the official JoinLobby docs do not promise an
  automatic leave of the previous lobby, so CUO never depends on one".
- A save is a multi-world repository: one archive per world, keyed by an immutable world identity, and the display name is
  free to change.
- A save holds every member present at the cut; a restore is repair mode with minimal loss, per entry, and an entry whose
  content no longer exists is skipped with a recorded reason rather than failing the whole cut.
- The save is independent of the game's own save file: CUO never writes it and never reads it.
- A mid-run cut is armed by the event that asks for it and taken by the host's pump at one seam, never inside the
  callback that asked for it.
- **Character selection happens before loading a new game.** A guest can confirm in advance and close Play.
  Changing the selected portrait withdraws that confirmation. Start confirms the host's choice and asks anyone
  still choosing to finish. While the party waits, guests cannot dismiss the invitation. The host can cancel
  with the same button or go back to the run settings. Cancellation keeps confirmed guest choices. The native
  buttons show confirmed players over total players. Hover to see outstanding names, including the host.
  The host counts each handshaken member once and updates the group on arrival or departure. Only a full group
  commits. The committed snapshot precedes `WorldJoin` and supplies the initial loading portraits. A new menu
  starts a fresh selection. Tutorial, saved characters and late entry keep their own paths.
- **The start gate pauses the world while the party loads together.** The 30 s recovery timer starts at the load gate, never during character selection.
  `StartGateCoordinator` pauses world time and keeps the loading screen visible. The camera input and local body physics
  read the live gate. The game's own movement permission stays with the body even if readiness arrives before body tracking.
- **Continue retries stop for each member on arrival.** `GameAdapter/Run/StartGateJoinPump.cs` retries while the
  restored run has a committed baseline. Arrival closes that member's automatic invitations and character handovers.
  A voluntary menu return leaves the player in the lobby. A slow teammate still receives retries. The host's wait
  text names only the slots the gate holds. A descent renews entry for its participants, a new run for the lobby.
  Reconnects, explicit re-entry requests and respawns keep their targeted paths. Run end closes the retry window.
- **A wait may only say what the client can SEE.** `Run/SessionWaitPolicy.cs`: "a wait may only say what the client holding the
  facts can SEE, and the roster it prints must be the set the gate is actually waiting for"; the host owns the gate and its
  countdown, while "a member's row arrives already in-world, so a member waiting on a third player usually has nothing to name,
  and the host's flag being false covers the menu, loading and 'no report yet' alike" — the wording is built to say no more
  than those facts support.
- **The whole world's pace is one ladder of `Time.timeScale` values the game sets.** `PlayerCamera.cs:654-700`: Normal `1f`,
  Fast `5f`, SuperFast `20f`, UnconsciousFast `25f`, DyingFast `3.5f`, Slowmo `0.16f`, Paused `0f` — and the setter refuses while
  `PauseHandler.paused` or a death screen is up unless forced. That ladder is what a world-time rule has to move, which is why
  CUO re-broadcasts the host's speed rather than recomputing it.
- **The tutorial is a course the game plays, and finishing it is what unlocks a run.** `BasicCourse`, `CraftingCourse`,
  `FirstAidCourse` and `EscapeCourse` are all `TutorialCourse` scripts that speak `Locale.GetTutorial(...)` lines and wait on the
  handler's own flags (`finishedTalking`, `blockQueueEmpty`); `PreRunScript` refuses a run while `didbasiccourse` is 0, so the
  course is the gate and not an optional screen.
- **The gate's panel is a corner strip over the frozen world, never a blackout.** `Plugin/StartGateOverlay.cs`: the waiting text
  sits "in a translucent panel pinned to the BOTTOM-RIGHT corner (the loading screen's own info slot) over the LIVE frozen
  world. No full-screen blackout: the gate freezes the world behind it and the panel keeps the wait readable without turning the
  wait into 'a black screen' (the original black-texture attempt)" — and it is drawn at the point in the frame the HUD would
  have been drawn, "with the start gate holding the HUD back".
- State that is in flight at a cut is classified per class — captured, resolved before the save, or dropped — and never
  silently kept or silently lost.
- **Presence is keyed by the account, and three one-shot messages converge on a repeat.**
  `MemberPresenceTable.cs` keeps the roster "keyed by SteamId, stable across reconnects", with each member's scene state.
  `SessionControlConvergence.cs` records why three of them needed their own re-report (sync-coverage rows R3/R4): the lazy-P2P
  swallow window "drops frames the sender never learns about, and three of them had no re-report at all: a swallowed
  `SceneState` report left the host without the member's InWorld edge (no world-entry fan-out, no entity sync, the guest's own
  60 s start-gate valve back to the menu as the only escape), a swallowed `WorldReady` left the guest waiting at the gate
  although the host had released it, and a swallowed `HandshakeAckAck` left the host's member unconfirmed for the whole
  connection".

## Refusals

| Condition | The player reads |
|---|---|
| a member tries to act in the world before it is placed | the world interaction is refused; the placement is retried |
| a continue finds a stored key no present peer claims | that entry waits for its owner rather than being given to another |
| a restore entry's content no longer exists | the entry is skipped and the skip is reported |

- **World speed follows two rules.** The initiating player applies a permitted manual speed locally and the host confirms it for the group. The host separately evaluates [automatic acceleration](../mechanics/sleep.md) for all living players in the world. By default both sleep and knockouts count. The host can require sleep or turn off automatic acceleration.
- **The authoritative speed is re-broadcast, not trusted once.** `WorldTimeMsg` is "sent when the host's speed changes, as the answer to a guest's request (even when the speed did not change — the initiator is waiting for the verdict), when a member (re)enters the world, and every 5 s as an idempotent self-heal" — because direct `Time.timeScale` writers "and local-only effects can move a side away", and the next broadcast brings it back.
- **Entry repair rides the guest's readiness window, not a blind timer.**
  `src/CasualtiesUnknownOnline.Runtime/Session/World/EntryRepairSchedule.cs`: the entry group and the tables re-sent on a
  member's InWorld edge are "one-shot over a reliable transport whose retry only covers a lost frame while the peer is
  reachable", and the documented lazy-P2P swallow window "drops everything sent before the session is up", so the heal
  "rides the guest's own readiness window instead of a blind timer" — `SessionControlConvergence` re-asserts the member's
  scene report every 5 s until the entry-group completion marker AND the start-gate release are both in.

## Who judges

The host owns the run, the world and the cut. A member owns its own body and its own character data; on a continue the
stored character is handed to the client that can apply it.

## What travels

Membership and host rules; the world's state as the kernel streams it; the checkpoint at a cut; the stored character data
and world diff a restore delivers.

## What the player sees and hears

The lobby lists the party. During loading each participant has a seat inside the opening pod or on the ground
of the next layer. The host sends the group as players enter or leave, so teammates appear before their bodies
are ready. A seat with no known character remains empty until its portrait is known. The game's own image
remains in place for one person. These figures follow the original animation and take no input. They have no
effect on readiness. After a continue each player returns to their own body.

## Records

Decisions 162–170 (save identity, salvage, repository, independence from the native save, cut arming, in-flight classes),
242 (layer ownership). Human pages: `../../en/internals/state-and-snapshots.md`, `../../en/internals/save-archive.md`.

## Gaps

- The exact member-facing steps of a rejoin (what a member sees while the host has not started the run) are not recorded
  here yet.
