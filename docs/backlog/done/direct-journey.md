# Character choice and story progression

- Status: Done
- Priority: Critical
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 2 | visual + machine | Host and guest choose different characters before play via the native selection flow. A guest cannot start the shared world; continue must retain each character. |
| 2b | visual + machine | Use the guest's native Play button for a one-run choice. Play Exp, return to the same lobby without choosing, then start a fresh world: prompt again and accept Milky. Compare with continuing a save, including a player without a saved character. |
| 2c | machine | Joining while both players are at the menu does not send world re-entry requests. Joining an already-running world still recovers from a lost invite with bounded requests. |
| 18 | visual + machine | Jump to layer 10 together. Both stand at the intended top entrance, clear of solid blocks, with the same generation. |
| 19 | visual + machine | Layer 12 dialogue distinguishes the researcher from the test subjects in each view. |
| 20 | machine + visual | After the researcher falls, compare health, escape phase, red lights, music, focus and jumping on host and guest. |
| 21a | machine + visual | Split only a mixed party. Read each actual chip, including removal by a mod. After dialogue, guide chipped subjects to the normal door and tell unchipped subjects why attacks are locked. Do not send anyone through automatically. |
| 21c | machine + visual | Each chipped subject leaves play on triggering the door ending. The last departure unlocks attacks immediately, without waiting for the ending to finish. Earlier hits must not start escape later. Chipped subjects finish their own stories and watch the escaping group. Swap host and guest roles; also check multiple departures and disconnects. |
| 21b | machine + visual | All chipped: keep the normal door and story together, with no early ending or split. All unchipped: escape as one group. |
| 22 | machine + visual | Freeze bodies during layer 11 ascent and story scenes. Wait for every relevant participant, not finished spectators. Exercise different completion orders, leave and retry without early menu return or a stuck barrier. |

## Verification

**2 and 2b, development-game evidence** On 2026-12-20, a sandbox IP-direct
pair ran build
`0.1.0+6dad0ff25ea3477bfead6bcc8c68008aca748d00-dirty`; both clients logged
the Game Adapter patch set installed and verified. The host and guest joined
at the menu before either started a run. Each native picker reported all three
portraits interactable and no solo-lock tooltips. In one run, the guest
confirmed Experiment (index 0) through the native Play-screen Start button and
spawned with `charType=0`. The host then returned to the menu while retaining
the IP-direct session; the guest did not choose a new character there. When
the host started another fresh run, the guest's native picker appeared again
with all three choices available. The guest confirmed Milky (index 1); the
resulting bodies were host Dune (`charType=2`) and guest Milky (`charType=1`),
and each peer's remote clone reported the other's type. Both solo unlock keys
were unchanged. The full 1280x770 guest-window capture
shows
the native character page and its localized confirmation button. This is
development-build behavior evidence, not clean-commit acceptance; it does not
cover Continue, an unclaimed saved character, or Steam sessions.

**2c** On 2026-12-20, native-code tracing confirmed the host scene is
applied to session membership by the handshake before session activation. The
old join window ignored that fact and repeatedly requested re-entry while both
peers were at the menu. Join recovery now arms only when the handshake confirms
the host is in a world; a later host-entered-world scene report still handles
the opposite arrival order. A new state-machine test protects a menu join; a
sandbox pair verified the native new-run and guest-choice flow. The dropped-
invite recovery path remains covered by existing window tests; its separate
live scenario is still pending.

**2 and 2b, clean-deployment pair acceptance (2026-12-22)** The host and
guest ran artifact
`0.1.0+1026a3f19db5446410c234d8fd97b42078f2bdaf` on game build `27388784`.
Both clients installed and verified 366 Game Adapter patches. `character-choice`
passed in 36.0 seconds. The guest used the native Play-screen confirmation to
choose Experiment in one fresh run, then returned to the same lobby without
preselecting and chose Milky in the next. The case verified each spawned and
remote character and confirmed the solo unlock keys did not change.
`character-continue` passed in 36.2 seconds. Both players left the run,
selected another portrait from their saved one, continued the same save, and regained their
saved bodies and character types.
This run covers the native guest choice, a second fresh run with no prior
selection, and a basic Continue cycle. It does not cover an unclaimed saved
character, Steam sessions, or the dropped-invite recovery path in a live run.
Report 18 now has a paired arrival run recorded below, with explicit
body-to-block clearance still unverified. In the same run,
`late-layer-switches` passed. `last-layer-gate` first missed a surgery clamp
pointer target, then passed as a standalone case on the same build; the
intermittent first attempt remains recorded in its local report and is not
evidence that the story scenarios are complete.

**18, native-console paired acceptance (2026-12-22)** The focused clean-commit
run reached GUI layer 10 through seven calls to the original game's
`ConsoleScript.ExecuteCommand("skiplayer")` route. Both clients completed
`biomeDepth=9`, stood at `(0, 504.615)`, and reported identical 1024×1024 world
fingerprints. Both final frames show `Layer 10 — WHERE WE MUST REACH`. The
case had 1,031 host and 1,287 guest warnings, with no errors. Both clients
logged that the supported-entrance search found no candidate and retained
native placement. The paired arrival passed, but that run did not establish
the adapter's selected entrance or body-to-block clearance.

The clean mixed-character follow-up used artifact
`0.1.0+049f7475592e73258cab471a0cb9bd3632beb023` on game build `27388784`.
The native picker selected Dune for the host and Milky for the guest. Both
clients reached GUI layer 10 with standing, alive bodies, saw the layer title,
and reported the same 1024×1024 terrain fingerprint ending
`8193833123D6CFA7`. The adapter logged supported top-entrance positions
`(3.00, 497.72)` and `(3.00, 497.25)`. Each position matched its client-local
body reading, and both live-body probes reported `ground=true, blocked=false`.
The case passed in 119.6 seconds with 0 errors. Warning counts were 1,026 on
the host and 1,029 on the guest. Three guest local layer-modifier draws differed
from committed draws before applying the host values. These finite warnings
remain visible in the evidence. Both clients logged a native fallback at the
intermediate GUI layer 9, then found supported landings at GUI layer 10.

Report 18's tested local mixed-character arrival and clearance criterion now
passes for this fresh-world seed. The native command method was invoked by the
acceptance driver, not typed in an active console window. Different seeds and
remote-network play remain unverified.

**18, fixed-seed arrival and positionless Continue (2026-12-23)** On
`2e5745d30`, a clean paired `layer-arrival` run failed at depth 9. Both bodies
were grounded with overlapping standing colliders. On `cd571a092`, both
clients reproduced the overlap on the same layer-end snapshot and found a
supported floor eight steps from the entrance after generation. Continue
skipped the landing search with a positionless character restore pending.

The corrected floor clearance was replayed twice on
`df60b63952416333dffe3cf47337315ddbfbf7fd` using the failed generation
baseline on both clients. Dune and Milky selected the same supported entrance
at `(4, 476)`, stood at their respective heights with `ground=true` and
`blocked=false`, and reported the same terrain fingerprint. Both focused runs
passed with zero case errors.

The positionless Continue path was then replayed from an isolated copy of the
same layer-end archive with both character positions set to null. Both clients
emitted a fresh `LayerArrival` at depth 9, settled at the shared supported
entrance, reported `ground=true` and `blocked=false`, and produced the same
terrain fingerprint. The restored fixture used the native Experiment body on
both endpoints. The Dune/Milky mixed-collider behavior remains covered by the
fresh-transition runs above.

**19, paired layer-12 dialogue check (2026-12-22)** The host and guest each
identified the native scientist Talker and their own subject Talker while both
were speaking. On both clients the scientist's rendered bubble was distinct
from the local subject's thought line. The host and member captures show the
researcher text beside the researcher and the subject line over the player.
The host and member logs also show player-bubble reports or broadcasts and
replay on the peer clone. This covers one local IP-direct pair. The enclosing
`last-layer-gate` case later failed in the cargo-surgery pointer fixture, so
that failure does not extend the report-19 verdict.

Report 19 passes for the tested local pair. Remote-network play, Steam sessions
and other story states remain unverified. The earlier runs did not include the
row-20 health, alarm, focus and jump probes. The clean-commit row-20 run below
supplies that local paired evidence.

**Earlier `last-layer-gate` passes (2026-12-22)** Two fresh sandbox pairs ran the
whole case with artifact
`0.1.0+049f7475592e73258cab471a0cb9bd3632beb023`. Both cases passed. The first
passed in 63.4 seconds and the repeat in 59.9 seconds. Each client reported no
case errors. After the guest began escape, the host observed its escape state.
Cargo moved through stage 2 and was released at the extraction threshold; both
hoses attached and guest surgery unlocked its door. The host's surgery door
stayed closed and its timer stayed off.

These two runs strengthened the paired escape and surgery evidence. They did
not include the researcher-hit, health, light, music, focus and jump checks for
row 20. The runs covered two fresh local IP-direct pairs. The report records
the game build as unknown; the installed app manifest names build `27388784`.
Steam sessions and remote-network play remain unverified.

**20, clean-commit researcher hit and escape response (2026-12-22)** A fresh
local IP-direct pair ran `last-layer-gate` on artifact
`0.1.0+c2eae59c6b70502930bdb2e3507f346885fd03ce`. Both client logs confirm the
loaded artifact and 366 verified Game Adapter patches. The guest's native shot
hit `Scientist`; both clients then reported the same `Escaping` phase with the
researcher-shot state. Immediate post-hit health matched the pre-hit baseline
on both clients. Both clients later read all 46 lights red, playing escape
music and focus 100. Host and guest native jumps were each observed by the
owner and the peer clone. The guest completed cargo surgery and unlocked its
door while the host door remained locked. The case passed in 83.0 seconds with
6 host and 7 guest case warnings and no case errors. The acceptance report
records the game build as unknown. It does not capture the instant of the
researcher's fall at the one-second frame interval. See the
[paired checks](#verification-by-build).

Report 20 passes for this tested local IP-direct pair. Steam sessions and
remote-network play remain unverified. Reports 21 and 22 remain open.

**21/22, Merc-ending barrier follow-up (2026-12-23)** A clean paired
`ending-identities` run on artifact
`0.1.0+b7c57cfbc109667db9c30ab801faf02257e09394` rechecked the host-only and
dual-Merc carried-scarf routes. Each Merc receipt completed, the normal-route
guest waited at the surface barrier in the host-only route, and the settled
depth-11 reads confirmed the direct Merc observer flag, hidden body renderers
and disabled physics. The dual-Merc case did not measure a frame-synchronous
transition bound. It does not cover the guest-only route on this artifact,
custody changes, disconnect or retry behavior, the other row-21 chip and
escape branches, or all row-22 completion orders. See the
[individual ending follow-up](individual-mercenary-ending.md).

## Architecture follow-up

This ticket also owns the 601-line `WorldService` split. Extract the remaining story, run and layer coordination by responsibility, then remove its architecture-debt entry only after focused callers and lifecycle tests pass.

### December 24 delivery plan

Use the 2026-12-22 paired character evidence and the December 23 clearance replay for 2, 2b and
18. Keep the established 19 and 20 dialogue and alarm results. Check a Continue with no matching
member character, missing entry instruction, and mixed laboratory outcomes against the existing
tests and native actions. An ordinary party, an early hit, each door departure, an observer,
opposite roles and each barrier transition are separate assertions. Reuse personal Merc evidence
here only for its shared barrier. The separate Merc ticket owns individual scarf qualification.

The architecture ledger also assigns `RunCoordinator` and `WorldStateMessageService` to this
ticket. Give native scene presence and restore-before-report ordering to a local scene object.
Keep phase transitions in the coordinator. Send targeted and group invitations through a common
invitation-before-checkpoint path, retaining roster seeding, retry behavior and fresh character
choice. Let the run projection own kernel binding, and the message owner qualify the received
layer clock. Pair the adopted-run subscription with disposal. Preserve the story channel's layer
and session reset order. Test session teardown, entry, restore, countdown and descent before
removing all three line-count exceptions.

The players who have finished the lab dialogue need to know their next local action while
still moving and watching their teammate. Before that point leave room for native speech. A
mixed party gets a short role-specific instruction above the lower-right controls. No modal or
extra dismissal is needed. Hide the hint during menus, personal story playback and spectating.
Opening and closing a panel must return to the current step. A chipped player walks to the door
themselves. An unchipped player waits until the last chipped player leaves, then can shoot without
waiting for a receipt. A teammate's absence or new chip state must refresh the instruction.
A uniform party retains the native flow. Check the actual two windows, control lock, door position,
receipt and observer state together. The two players finish in different orders. The earlier
finisher must remain in the run until the party can leave.

### Entry, restore and lifetime checks, December 24

The host now sends a group invitation or a targeted recovery through `WorldEntryInvitations`.
A failed first send cannot publish a checkpoint ahead of the invitation. `WorldRunProjection`
owns kernel subscriptions. `WorldStateMessageService` applies the run-clock and layer-stamp
rule. `RunSceneBody` binds the current native body and applies a pending position before
the host learns where to render the clone. Disposing `WorldService` also detaches its checkpoint
adoption callback. Before that repair the disposed service still received epoch 2. The test now
sees only the live service receive it. The first 262 focused tests, 46 additional restore and
entry checks and 101 architecture checks passed. The three debt entries above were removed.

For 2b and 2c, `new-member-continue` passed in 58.1 s on game 27388784,
`0.1.0+c0b9b4bbb2aaeadc5c5ad21093e8b87ea735195e-dirty` (54 installed files verified).
The first member connected at the menu, had no pending entry and made no re-entry request.
The host then saved without that player and continued as Experiment (0). The isolated
acceptance member deliberately missed the first entry instruction on joining that live run.
The host received exactly one re-entry request. The native portrait selection appeared,
confirmed Milky (1), and the member's selected and spawned characters were both 1.
The case logged 4 host and 2 guest warnings,
zero errors, and both owned processes exited. The 12-request cap and expiry are tested with
a controlled clock in `ReentryWindowTests`. No full-length timeout run was required.

### Dialogue timing and departure, December 24

Entry and architecture changes shipped in `cde1f3652`. All 8,091 runtime checks passed. After
moving the source quotes and the three file counts, all 920 gates passed. Format returned zero.
The new member's guest frames 068 and 069 show the native Milky portrait and description.

For the lab, the native first thought releases item use before the researcher's last line.
Use the coroutine's first actual door-distance check for the mixed-party instructions. Respect
the early native unchipped release for a uniform party. Keep the wait and released hints mutually
exclusive with the game's late gun tip. The door, attack, end screen and spectator camera remain
native actions. Check both directions with a live pair before accepting the change.

Two regression cases caught a second race. A chip change or new member between reports could
deny a hit now and replay it at the next door crossing. Consume each attempt on the decision
that evaluates it. The already accepted escape remains a separate lasting fact. Use the same
body and carry release for door and Merc observers, while only the active story owns the
local cutscene flag.

### Close-range dialogue, December 24

In the first paired split run, host frame 064 duplicated a private thought. Guest frame 104
overprinted two contradictory choices at almost the same screen position. Both local narratives
already own the conversation. Keep the scripted subject's lines local at their exact call site in
`ScientistCutscene`, including entry and response. Keep the researcher's separate native speaker,
regular teammate speech and later escape callouts. Filtering by punctuation or translated text
would miss other languages and mods. Check overlapping bodies in both views during the dialogue
and at the role-specific prompt. The guest was still in its own second thought when the old
researcher-only skip timed out. Advance both native speaker timers after observing the scene.

### Lab routes and retry, December 24 (UTC)

Reports 19, 21a–c and 22 passed the following local paired checks on game 27388784.
Both runs verified 54 installed files for
`0.1.0+cde1f3652d1998481981d6690e8a9d3c2d99659b-dirty`.
Times below cover the case including setup. The two count columns give warnings/errors.

| Run and case | Time | Host | Guest | Deciding observations |
| --- | --- | --- | --- | --- |
| split-host-b / lab-chipped-host | 35.6 s | 0/0 | 0/0 | Host used the door. Guest could shoot at 23:49:59.306 while the host still had its own note open at 23:49:59.972. Host watched, then both finished. |
| other-routes / lab-chipped-guest | 36.7 s | 0/0 | 0/0 | Guest used the door. Host was released at 00:38:25.407. Guest was still reading at 00:38:25.956, watched at 00:38:26.547, then left spectator mode when both finished. |
| other-routes / lab-all-chipped | 64.0 s | 6/0 | 6/0 | Guest finished first and remained frozen until the host crossed the door and read the note. Both received outcome 1. |
| other-routes / lab-all-unchipped | 65.1 s | 5/0 | 6/0 | Guest shot the researcher. Both entered escape. Host read first and waited frozen for the guest. Both received outcome 2. |

The second pair used the native menu and a new run in the same room between cases.
Both pairs closed automatically. Warnings outside cases were 1/2 and 1/1 respectively
(host/guest), with zero errors. Times in the observations above use local log time.
The tests changed chip state with the native setter after entering the lab. Neither
mixed pair accepted an early attack or advanced automatically. After a door crossing the
departing player had no active physics or visible body. The two mixed outcomes were 1
and 2. Both roles left spectator mode on completion. The final escape note was staged
directly after real escape began. These runs do not measure traversal of the escape map.

Both windows passed the simultaneous speaker and private-thought check before any prompt.
In `split-host-b`, frames 064 on each side show the separate local actions above the
speed control, with the subject and researcher clear. Guest 069 shows the shooting
instruction. In `other-routes`, frames 072 show the reversed instructions. Host 149
and 220 show no split instruction. Guest 155 and host 228 show the waiting message for
opposite completion orders. The modal guard reads the current hint on every draw.
Panel suppression was checked in code. The observed prompts were Chinese.

The three-person door and disconnect cases, a chip change between reports, a late join,
and either reader leaving use deterministic tests. The surface ascent and separate
Merc routes reuse the [related findings](individual-mercenary-ending.md).
A further integration test found a departed identity still visible to the story channel
after the host ended the run. The host now clears that channel when dropping its run.
The guest clears it on an accepted run-end notification. The test first failed on the
retained identity and now checks both resets, release when the last reader leaves,
rejection of an old receipt at the same layer and a successful retry. These final
cleanup paths passed in the 55 focused tests after the paired runs. The live cases
above used the build before that cleanup change. Individual scarf custody and
spectator rejoin retain their own ticket.

## Verification by build

- **2026-12-22, `049f74755` and `c2eae59c6`.** In `last-layer-gate` the scientist and player had distinct
  identities and active native dialogue on both clients. The guest started the escape. The host observed
  the capsule at stage 2 and its detachment. Four clamps opened and two hoses attached during guest surgery.
  The timings and isolated door states are recorded under reports 19 and 20 above.
- **2026-12-22, fresh layer arrivals.** Using the native skip command from depth 2 through depth 9,
  `97462fb4c` and `049f74755` passed the initial and mixed-character checks. On a new seed `2e5745d30`
  failed after 184.3 s. The standing colliders overlapped even though both clients reported ground.
- **2026-12-23, replay of the blocked entrance.** On `cd571a092` both clients reproduced the overlap.
  On `df60b6395`, fresh `layer-arrival` replays passed in 113.4 s and 126.7 s. The host/guest warning counts
  were 1,026/1,032 and 1,027/1,032. Both clients settled at (4, 476) and the 1024 × 1024 terrain fingerprints
  ended in `DB680AD464431277`. For `layer-arrival-positionless-continue` set each saved character's position
  to null in an isolated copy of the layer-end cut. This separate replay passed in 29.5 s with 259/257
  warnings. None of the three case windows contained errors. The positionless case used the Experiment
  body on both clients, so the mixed-collider result relies on the two fresh transitions.
