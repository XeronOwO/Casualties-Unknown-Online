# Individual mercenary ending paired acceptance

- Batch: `individual-ending-20261222-2053d`
- Run date: 2026-12-22 UTC
- Tested commit: `86d13049bd28de4fd8abbd98ee38aaff992ce5dd`
- Game build: `27388784`
- Mod artifact: `0.1.0+86d13049bd28de4fd8abbd98ee38aaff992ce5dd`
- Selection: `ending,ending-identities`
- Result: both cases passed in 201.5 seconds total
- Raw reports and frames: local ignored output under `.acceptance/individual-ending-20261222-2053d/`

The runner deployed and verified 54 files on its two owned game clients. It
closed those clients after the run. No user-owned game process was used.

## Route readings

| Case | Machine reading | Result |
|---|---|---|
| No scarf | At depth 10, host and guest each selected `SurfaceBreach`. Both reached depth 11 with the normal route. | Pass |
| Guest carries scarf | Guest selected `Merc`; host selected `SurfaceBreach`. At 04:55:33.399, the host was still at depth 10 with `waitingForParty=true`. The guest's receipt was ready at 04:55:41.821 and confirmed at 04:55:41.888. Both then reached depth 11. The guest's local state was observer, `bodyVisible=false`, and `bodySimulated=false`. | Pass |
| Host carries scarf | Host selected `Merc`; guest selected `SurfaceBreach`. At 04:56:27.397, the guest was still at depth 10 with `waitingForParty=true`. The host's receipt was ready at 04:56:35.823 and confirmed at 04:56:35.896. Both then reached depth 11. The host's local state was observer, `bodyVisible=false`, and `bodySimulated=false`. | Pass |
| Both carry scarf | Both selected `Merc`, each receipt became ready and was confirmed, and both reached depth 11 with observer state true, local body hidden and local simulation disabled. | Pass |

The scarf was placed in each player's body inventory slot by the acceptance
fixture. It was carried during these runs. The fixture did not separately equip
the scarf as worn gear.

The first case's native route-start log contains one `SurfaceBreach` start per
client. In the guest-only case the host's log contains the normal route and the
guest's log contains the Merc route. The host-only case reverses those results.
In the two-scarf case both clients log a Merc route start. The route set on the
run identified only the qualifying player in each one-scarf case and both
players in the two-scarf case.

## Isolation and visual review

The acceptance recipe compared each client's local Biopod result state with
the other client's state before and after the interaction. The other client's
state did not change in the sampled comparisons.

Per-client frames were reviewed alongside the state reads. The no-scarf frames
show the normal story transition. The guest-only frames show the scarf and the
Merc story caption for the guest, while the host frame shows the normal route's
waiting message. The host-only case shows the reciprocal wait state on the
guest. In the two-scarf case, the end-screen frames show the observer action.
Frames are sampled every 700 ms, so some dialogue captures fall on a fade and
do not show a complete page. The frame record supports the machine readings
without proving every moment of either full native story.

Useful captures include `frames/host-043.png`, `frames/guest-043.png`,
`frames/guest-078.png`, `frames/host-086.png`, `frames/guest-146.png`,
`frames/host-198.png`, and `frames/guest-198.png` in the local batch directory.

## Logs and limits

| Case | Host warnings | Guest warnings | Errors |
|---|---:|---:|---:|
| `ending` | 7 | 7 | 0 |
| `ending-identities` | 10 | 7 | 0 |
| Outside case windows | 0 | 0 | 0 |

The runner log includes example-content warnings, route-activation conflict
rejections after the run route had started, and inventory projection or
snapshot-divergence warnings during fixture-driven item changes. The aggregate
counts are retained here without treating them as clean-log results. The
item-custody readings need follow-up under the carried-item custody work. No
case reported a product error.

The following remain outside this acceptance run: separately worn scarf,
transfer or drop before the route decision, simultaneous exits, disconnect or
reconnect during playback, reversing which account hosts, and a live Continue.

## Follow-up, 2026-12-23

The current-build follow-up used game build `27388784` and artifact
`0.1.0+b7c57cfbc109667db9c30ab801faf02257e09394` on a fresh owned pair. The
`ending-identities` case passed in 80.3 seconds with 7 host warnings, 11 guest
warnings and no case errors. The runner reported no warnings or errors outside
the case windows. The raw run, timeline and frames remain under the ignored
local directory `.acceptance/playtest-followthrough-20261223-ending-identities-b7c57/`.

The earlier `b5da09ebb` fixture passed this focused case three times after the
receipt callback timing fix. Those reports counted the receipt and settled-body
readings, but their `observer` field was inferred from depth and route. The
`b7c57cfbc` fixture now reads `StoryPlayback._mercObserver` directly, and the
existing lab-arrival assertion uses that value. This follow-up is the direct
observer-state verification.

| Scenario | Current-build reading | Result |
|---|---|---|
| Host carries the scarf | The host's Merc receipt completed with `storyReceipt=3`; the guest stayed at the surface barrier on the normal route. After both clients reported a settled depth-11 layer, the host's actual observer flag was true, its body renderers were disabled and its physics were not simulating. The guest retained its visible, simulated normal-route body. | Pass |
| Both carry the scarf | Both Merc receipts completed. After each client reported a settled depth-11 layer, both actual observer flags were true, both bodies were hidden and neither body was simulating. | Pass |

The immediate receipt read can precede observer entry. In the dual-Merc run,
the guest was first sampled at depth 10 waiting for the party. Its receipt had
already been confirmed. The host's next receipt sample had reached depth 11,
with its actual observer flag still false. The case waits for each
`layer-state` to report `worldExists=true` with generation and regeneration
inactive before checking the local observer, departure, renderer and physics
states. Both clients then passed those settled-state checks. The run proves the
settled destination for these two route assignments. It does not establish a
frame-synchronous transition bound.

The sandbox guest also logged `SteamAPI.InitEx` and Unity Steam-initialization
errors at startup, before the case window. The local IP-direct pair still
connected and passed. Steam interoperability was not exercised. These startup
lines are not included in the runner's outside-window count, so that `0/0`
summary is limited to the window the runner measured.

The current commit rechecked the host-only and both-Merc assignments. The
guest-only and no-scarf assignments remain supported by the earlier
2026-12-22 artifact and have not been rerun on `b7c57cfbc`. Worn-item
qualification, custody changes before the route decision, simultaneous exits,
disconnect or reconnect during playback, host assignment reversal and live
Continue were open at that checkpoint.

## Lifecycle and camera checks, 2026-12-25

Both runs used two owned IP-direct clients with isolated saves. The
deployment verifier matched all 54 files on each pass. The working tree
was based on `cabe08d6ed83583c4bd078254f778dc9c86641be`. The hashes
below distinguish the tested Game Adapter assemblies on that base. The
same build version alone would not distinguish the revisions.

- **Host observer and both observers.** The former guest sandbox hosted
  a second sandbox. The host carried a scarf, confirmed the paper and
  followed the other player's actual camera target. Stop restored its
  paper. After restart both carried scarves and neither paper offered
  Watch. Both displayed the native menu action. Invoking it on the host
  returned both clients to the menu. The host follow frame was 083 and
  both papers were visible in frame 155. The laboratory title did not
  cover the receipt. The `ending-identities` case passed in 118.6 seconds
  with 7 host and 8 guest warnings, zero case errors. Game Adapter
  SHA-256 prefix `2CA95E607B2761AB`.
- **Regression found during Continue.** An earlier check required every
  renderer to be visible before reporting a visible body. A single hidden
  sprite masked other visible parts. Counting any enabled, active and
  unsuppressed renderer exposed a restored observer with the right target
  and physics but a visible attachment. Character restore alone preceded
  the replicated checkpoint. The revised path reapplies the local body
  rule at restoration and on the first lab decision.
- **Guest wearer and returning observer.** The host dropped the scarf.
  Both sides saw no owner. The guest picked up the same nonzero item ID,
  equipped it and no longer held it in hand. Concurrent exit requests
  reached each game's native frame and produced one route start per
  client. The saved cut named the guest alone. The guest disconnected
  and rejoined during playback. The host's reading body and surface
  route survived. The guest finished its own story and the pair descended.
  The guest watched the host from the receipt and returned to it.
  Continue restored the same identities. Both that entry and a subsequent
  in-lab rejoin showed a departed observer with no active visible sprites
  and no simulated rigidbodies. The camera target matched the HUD body
  and the watched ID was the host's. Stop held on subsequent frames and
  the camera could follow again. Case `merc-lifecycle` passed in 87.2
  seconds with 7 host and 4 guest warnings and zero case errors. Game
  Adapter SHA-256 prefix `86F29FE73EDA390B`, Runtime `3076E98A570D9772`
  and plugin `CFFB917A68CC35BE`.

The two views at frame 095 show different surface scenes. The guest
paper at 132 shows the watch action without a lab title over it. Frame
147 shows the idle Quick Actions and Esc hint above the lower controls.
At 179 the follow strip is back. The receipt test invoked its native
button event. Stop and reselection exercised the spectator control
interface used by Quick Actions. No physical keypress was simulated.
Concurrent arrival checks one host decision across two independent
frame clocks. It makes no guarantee of a common numerical frame.
The IP host always has the host role's network ID. Role reversal used
the previous guest environment as host with a new isolated peer.
Sandbox Steam initialization messages fall outside these IP checks.
Both tests used managed processes and confirmed closure of both clients.
