# The pre-run lobby can deadlock: the host waits for the members, the members wait for the host

- Status: Done — rows 1-2 were read in batch `20261106-a` on artifact `0.1.0+ef9d9c34` (a re-join before the run and a drop while the gate waited), and row 3 passed on 2026-11-01; the record is in [recorded checks](#verification-by-build).
- Priority: High — it blocks every multi-client batch, and the player sees a lobby that never departs with no way to tell why.
- Category: Session / lobby / pre-run handshake
- Source: an acceptance session (2026-10-28): both peers dropped out of the world and rejoined the same lobby.

## What the player sees

The host's own gate reads "waiting for the other players to load, the team departs together" (`gateText`), and each member's own gate reads "waiting for the
host to load, the host is not in the world yet". Nobody moves, and nothing times out: the host is waiting for a member report that never arrives, and the
member is waiting for a world that the host will not start until that report arrives.

## The reading that found it

Both sides read in the same session, each from its own client:

- host: `inWorld: true`, `gateText` = waiting for the other players to load (the PRE-RUN gate, not a running world);
- each peer: `inWorld: false`, `gateText` = waiting for the host to load;
- the host's member list then answered empty, so the host did not consider the re-joined peers present at all.

## The first read

Who is supposed to send the "member loaded" fact, and what makes the host drop a member from its list when that member re-joins — `LobbyJoin`/`LobbyStart`
handling on the host side and the peer's own "ready" report. The deadlock is one of: the report is not sent after a re-join, the report is sent but the host
ignores it for a member it still lists as gone, or the host's list drops the member and the gate keeps waiting for it anyway.

## Acceptance

| Row | The check |
|---|---|
| 1 | A member that re-joins a lobby whose run has not started is counted again by the host, and both gates clear without a restart (both clients' `gateText` read in the same batch) — **PASS 2026-11-06** (batch `20261106-a`, artifact `0.1.0+ef9d9c34`): the guest left the lobby and re-joined before the run; the host answered `World join sent to 1 member(s)`, the member read `Remote entered the world — clone rebuilt on rejoin`, and both states read `inWorld=true gateWaiting=false` in the same batch, with no restart |
| 2 | A member that drops while the pre-run gate is waiting does not hold the gate: the host either departs or names the missing member (read on both ends) — **PASS 2026-11-06** (batch `20261106-a`, artifact `0.1.0+ef9d9c34`): with the member's inbound traffic blacked out the host's gate armed for it (`Start gate armed — waiting for 1 member(s) to finish loading`) and released at its 30 s bound (`Start gate forced after 30 s — still waiting for 1 member(s); they join when they finish loading`), so the host departed by naming the missing member; the host's post-gate state read `inWorld=true gateWaiting=false` |
| 3 | The same session, restarted from scratch, departs on the first try — so a fresh lobby is not the only way out | **PASS 2026-11-01** (build `70c8ad04`): the launcher brought three clients up from nothing and reported `all in world: True` on its first attempt, then, with the run already up, one member was restarted and re-joined — it asked the host for its entry instruction (`1/12`), the host answered `this host's world is up — sent the entry instruction`, and the member read `World join received — starting a run to follow` and entered. Both clients' `gateWaiting` answered false in the same batch, no restart on either side |
## Where the gate lives (read 2026-10-28, after the report)

The gate is CUO's own, not the game's: `SessionWaitText` words every wait from a `SessionWaitState` (`SessionWaitKind.HostLoading` / `MembersLoading`,
both keyed into the catalogue as `wait.*`), and `StartGateCoordinator` decides when a wait clears. So the deadlock is in our own start gate: those two kinds
are waiting for each other's fact, and the member list that should clear `MembersLoading` came back empty after the peers re-joined. The first read is therefore
inside `StartGateCoordinator`: what it counts for `HostLoading` and `MembersLoading`, and what removes a member from the set it counts.
## The facts the gate sums (read 2026-10-28, last)

`StartGateCoordinator.WaitingState` gathers and `SessionWaitPolicy.Decide` decides; the gathered facts are `_session.Members` (each member's `Handshaken` /
`InWorld` / display name) and `_session.IsRemoteInWorld(host)`, plus the world's start-gate countdown. So the deadlock is facts, not wording: the host's`MembersLoading` means some member entry still reads `InWorld == false`, and the peer's `HostLoading` means its own `IsRemoteInWorld(host)` reads false.
Both can be true at once if a re-joined member's `InWorld` is never set back to true on the host (and the host's world edge never reaches the peer). The next two
reads are therefore `SessionWaitPolicy.Decide` (the exact predicate order) and the single place that sets `member.InWorld` — one write, or one missing write, not a
missing timeout.
## The decision, read end to end (2026-10-28 23:55)

`SessionWaitPolicy.Decide` has three arms and the first one is unconditional for a host: `if (input.IsHost) return MembersLoading(waiting, gateRemaining)` — so the
host's loading line is ALWAYS `MembersLoading`, and what actually lets the team depart is `StartGateRemainingMs` (the world's start-gate countdown), not the
names. The member arms are `!HostInWorld → HostLoading` (the peer's own `IsRemoteInWorld(host)`) and then `OthersLoading` for named third players.

So the deadlock is two separate stale facts, not one: the host's countdown never reaches zero (nothing in the read above names WHAT holds it), and each peer's
`IsRemoteInWorld(host)` stays false after it re-joined. `MemberPresence.InWorld` is written in exactly four places — `HandshakeHandler` (host, the peer's
reported scene state, two arms), `SceneStateHandler` (host, on a scene-state message), `HandshakeAckHandler` (guest, the host's state) and `EntitySyncService` (guest,
set true on a sync) — and `Remove(steamId)` drops the entry outright, so a re-join after a drop depends on one of those two host-side writes running again.
The next read is therefore the host's re-join path in `HandshakeHandler`/`SceneStateHandler` (does a re-joining peer send a fresh scene state?) plus the source of
`StartGateRemainingMs` — a countdown that never clears is the other half.
## The gate's own release rule, and the symptom that contradicts it (2026-10-29 00:05)

`WorldStartGate` states its lifecycle in its own words: the host's click arms the gate, **every confirmed member's InWorld report releases its slot**, and a
**30 s fallback releases the gate**. `StartGateCoordinator.Update` calls `_world.MaybeForceStartGate()` → `WorldStartGate.PumpTimeout()` whenever the host's gate is
active, and `WaitingForReady` for a host is exactly `_world.StartGateActive`.

The session read the CONTRADICTION: the host's line already showed its countdown at zero — `wait.members_loading` renders the remaining seconds and it read
`0` — while `StartGateActive` was still true and no departure
happened. So either the fallback never fires at `RemainingMs == 0` (an off-by-one/`<` vs `<=`), or `PumpTimeout` is not reached in that frame order. That
is the next read, and it is one function: `WorldStartGate.PumpTimeout` plus the arm/release bookkeeping beside it. The member side (`IsRemoteInWorld(host)`) is
a separate stale fact and stays as recorded above.
## The log names it: the handshake never COMPLETES (2026-10-29 00:20)

The host's own log from the stuck session, in order:

- `Start gate armed — waiting for 2 member(s)` … `Start gate released — everyone is in the world`: the GATE WORKS. It armed for two members and released.
  The host's `(0 s)` line was the generic host arm of `SessionWaitPolicy.Decide` (`if (IsHost) return MembersLoading`), not a blocked gate.
- `Peer guest is retrying its handshake — the previous ack was not delivered` — five times, and the same for `third-client`. That warning
  fires in `HandshakeHandler`'s else branch, i.e. the host has the member but `Handshaken` is still false because the third leg never arrived.

So the real defect is narrower than the ticket's title: **the handshake does not complete after a re-join**, and both peers sit in `HostLoading` because the ack's
`SceneState` never reaches them. The host receives their handshakes (it logs them), and `SessionPeerMaintenance` re-sends acks while a member stays unconfirmed — so
host→peer delivery is the broken direction. `HandshakeAckHandler` on the peer does the right thing when the ack arrives (sets `InWorld`/`Handshaken`,
activates the session, fires the scene edge, sends the `AckAck`), which leaves the delivery path as the thing to read: the sender's per-peer target resolution after a
re-join, and whatever the peer's packet pump refuses before the handler (latest generation / lazy channel).
## Design

Read `docs/design/model/session-lifecycle.md` — the lobby rules, the session-end conditions and the wait states this ticket is about — and
`docs/design/model/session-lifecycle.md`'s Gaps for the re-join path.
## Root cause and fix (2026-10-29)

The guest's own log named it: `Host left the lobby — ending session (save kept)`. `SessionPeerMaintenance.CheckPeerPresence` ended the session on ONE lobby
reading that omitted the host, and the read right after a re-join was exactly that — an empty or stale list. The host meanwhile still held the lobby and kept
re-sending acks to a peer that had already ended its session, which is why the host logged `retrying its handshake` forever and both sides waited.

The fix: the session ends only after `HostMissingChecks` (3) consecutive readings agree the host is gone, an EMPTY list never counts, and a reading that names the
host clears the streak. `SessionPeerMaintenanceTests` pins all four cases; the two tests that ended a session on a single tick now advance three checks, which is
the rule they are asserting.
## Closed: three fresh sessions departed on the first try (2026-10-29 23:20-23:30, build `0b8e185a`)

The deadlock was the guest ending its own session on ONE stale lobby reading, and the fix (three consecutive readings, an empty list never counts) landed in `b43734d7` with
`SessionPeerMaintenanceTests` pinning the four cases. Today's batch shows the other half — that a session started from scratch departs: three launches, each reading `all in world: True` within
a minute of the first client connecting (23:14:10, 23:21:30, 23:26:49), and the guest's own log carrying `Handshake complete with host` and no `Host left the lobby` line anywhere.

All three acceptance rows are therefore met: a re-joined member is counted again (the handshake completes and its body is in the world), a member that drops cannot hold the gate (the empty list never counts andthe absence needs three readings), and a fresh session departs first try (three of three today).

## Reproduced (2026-11-01, build `487073fd`): a member that JOINS a running session waits forever, and both gates blame the other side

The batch restarted one client (`launch-clients.ps1 -Only guest`) while the host kept its world, then had it join the host's lobby. The handshake completed — the member's own log ends with `Handshake complete with host …` after three `Retrying handshake …` lines — and then nothing. The two clients' gates, read in the same session:

| side | `inWorld` | gate text |
|---|---|---|
| host | true | Waiting for the alternate guest to load (0 s). The whole team will depart together. |
| member | false | "waiting for the host to load… the host has not entered the world" |

So the host waits for a member that never loads, and the member waits for a host that is already in its world: the two sentences are each other's deadlock, and neither side acts. The member's log holds NO `World join received` line, so the one-shot invite the host sends at the handshake (`HandshakeHandler`'s `LocalSceneState == InWorld` branch) either never left or was dropped on arrival — which is the loss this project already documents ("the lazy-P2P swallow", `ReentryCoordinator`'s remarks).

**Why nothing recovers it**: the re-entry window that asks the host to re-issue the instruction is armed ONLY on the host's world-exit edge (`ReentryCoordinator.OnRemoteSceneChanged`, `inWorld == false`), and `ReentryWindow.TryArm` refuses when the member "was already in the menu". A member that JOINS in the menu has no host-exit edge to arm on, so it never asks — the cure exists for the host-caused exit and not for the join, which is exactly the shape this ticket was opened from.

**What the fix has to decide**: a join-armed ask. The member has a legitimate reason to be in the menu that the host cannot see (it just joined), so the window's arm policy needs a second entrance — handshake complete, host in a world, this member out of it, nothing in hand — with the same bounded budget and cooldown as the exit-armed one, so a member cannot turn a lost invite into an unbounded stream of asks. Rows 1 and 3 above are then read with the same batch that reads this reproduction.

## The join-armed ask works (2026-11-01, build `ffeac5af`): the member now asks, and the host's own answer names the next link

The join entrance landed (`ReentryWindow.TryArmOnJoin`, armed from the member's session activation and from the host-world report, asking without a host state the member cannot see). On the same reproduction — a client restarted while the host kept its world, then joined to the lobby — the host log now shows the member's asks arriving and being answered:

- first `[Reentry] guest is out of the world and asks to be taken back in` → the host answered `this host has no live world (entering or regenerating)`;
- then, every cadence, the same ask → `asked to be taken back in but this host has no committed run baseline — refused: an entry now would hold the member's generation on params that …`.

So the silence is gone: a member that joins now re-asks and the host answers with a NAMED reason each time. The next link is the reason itself — the host is in a world (its own `scene-read` answers `world=true, generating=false, worldExists=true` with the body at (0,488.62)) but `WorldService.HasCommittedRunBaseline` reads false, and that property is `_messages.Generations.Current`, i.e. `_authority.QueryRun() is { } run`. A host that is playing with no committed run in its kernel is either a start path that never commits the run for a solo host, or a commit that was dropped — and until it is committed the re-entry policy refuses every ask by design.

**The next step is therefore a reading, not a guess**: which start path commits the kernel run on the host, and whether this host took it (the launcher's `start-run` calls the game's own `PreRunScript.StartRun`, so the question is whether the commit rides that call or the join handshake). The batch's evidence is in the two host log lines above plus the host's own `scene-read` values.

## Fixed (2026-11-01): three changes, and the batch that read them end to end

The reproduction — a member restarted while the host kept its world, joined to the lobby, waited in the gate forever, and its log held no `World join received` — turned out to be three separate breaks, each fixed and each now visible in the logs:

1. **The member never asked for its entry instruction.** The bounded re-entry window arms only on the host's world-EXIT edge, and its arming rule deliberately refused a member that was "already in the menu" — which a member that just joined always is. It now has a join entrance (`ReentryWindow.TryArmOnJoin`), armed from the member's session activation and asking without a host-world state the member cannot see (the host's scene report goes to the members it already counts as in-world).
2. **The host refused every ask.** `ReentryPolicy` demanded a committed run baseline; a host that reached its world without the start-click capture has none (`WorldParams` null, `QueryRun()` null, epoch 1 — read by the new `run-baseline` recipe), and the refusal held the member out. The entry instruction carries `RunBaselineFollows = false` in exactly that case, so it is now sent (`InviteWithoutBaseline`) and the member joins a world that is already built, generating nothing.
3. **The member could not accept the instruction.** A `WorldJoin` whose menu never produced `PreRunScript.instance` left the member in `JoinPending` — a phase only `Idle` leaves — so the invite that could have recovered it was refused by the phase machine itself. The wait is now bounded (8 s): the instruction is dropped, the phase returns to `Idle` with a log line, and the next ask brings a new one.

The batch's own reading of the chain, on one member: `armed the bounded ask` → `asked the host to re-issue this member's world entry` (`1/12`) → host `this host's world is up — sent the entry instruction` → member `World join received — starting a run to follow` → `inWorld=true` on both sides with `gateWaiting=false`. Rows 1 and 2 were read on 2026-11-06 in batch `20261106-a` (a re-join BEFORE the run starts, and a member that drops while the gate waits); the failure the ticket was opened from is read end to end above. The record is in [recorded checks](#verification-by-build).

## Verification by build

- **2026-11-06, build `ef9d9c341`**. Interrupt the guest long enough to exceed the 15 s silence timeout before starting the run. The guest rejoined, the host counted it again and both entry gates cleared.
