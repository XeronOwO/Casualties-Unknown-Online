# Protocol messages

[Documentation](../README.md) > [Reference](README.md) > Protocol messages

---

**After this page** you can look up what CUO puts on the wire: the one frame that carries authoritative
traffic, the four [envelopes](glossary.md) inside it, the header every envelope shares, the recovery
paths, and the id of every direct message outside the envelopes. The reasoning behind the design is in
[The four envelopes](../internals/envelope-protocol.md); read it first if you have not seen the kernel.

## One frame, one envelope

Everything authoritative rides one transport frame (`NetMsg.KernelEnvelope`, id 122) whose payload is a
`ProtocolFrame`. A frame carries exactly one envelope, and the kind is explicit so a receiver refuses
what it does not understand before it decodes the body.

The frame is checked structurally before anything acts on it.
`src/CasualtiesUnknownOnline.Protocol/Wire/ProtocolFrameValidator.cs` refuses:

- a frame that carries no envelope, or more than one;
- a header that disagrees with the envelope kind;
- a header whose sender is not the transport sender;
- a payload discriminator that does not belong to that envelope family;
- an unknown **critical** payload.

Presentation payloads are deliberately exempt: an unknown presentation payload is non-fatal, so a
future optional effect can ride the protocol without a new critical version bump. `KernelProtocolService`
calls the validator on every received frame
(`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`).

## The four envelopes

| Envelope | Direction | What it means | Source |
|---|---|---|---|
| `CommandEnvelope` | guest → host, and host → guest for a refusal | one intent, or one native observation, plus the refusal that answers it | `src/CasualtiesUnknownOnline.Protocol/Wire/CommandEnvelope.cs` |
| `CommittedBatchEnvelope` | host → guests | one atomic committed batch — the only confirmation that authoritative state changed | `src/CasualtiesUnknownOnline.Protocol/Wire/CommittedBatchEnvelope.cs` |
| `CheckpointEnvelope` | host → guest | one chunk of a complete state copy, on join, reconnect or gap recovery | `src/CasualtiesUnknownOnline.Protocol/Wire/CheckpointEnvelope.cs` |
| `StateStreamEnvelope` | host → guests, and guest → host for player reports | convergent high-frequency field updates | `src/CasualtiesUnknownOnline.Protocol/Wire/StateStreamEnvelope.cs` |

The frame and its enums: `ProtocolFrame.cs`, `EnvelopeKind.cs`, `EnvelopeHeader.cs` and
`WirePayloadType.cs`, all under `src/CasualtiesUnknownOnline.Protocol/Wire/`.

## The common header

Every envelope carries the same `EnvelopeHeader` fields:

```text
ProtocolVersion
RunEpoch
SenderId
MessageId
OperationId (when applicable)
BaseGlobalRevision
PayloadType
```

The run [epoch](glossary.md) is what keeps a previous run's traffic from polluting a new one: commands,
batches and state streams are dropped when their epoch does not match, and a checkpoint chunk set is
validated against the run identity the host announced with its world-join instruction
(`WorldJoinMsg.RunEpoch`) — refused before a chunk is buffered. An instruction that announces a run
also owns the sets that follow it: a `WorldJoin` sent while the host holds a run promises the
run-baseline checkpoint set right behind it (`WorldJoinMsg.RunBaselineFollows`), the host sends that
set immediately after the instruction (the instruction must come first — a set from a run the member
was never told about is refused), and the member drops the params it still holds and keeps its
generation from consuming randomness until the promised set restores. The handshake path keeps its
own order — its entry group, checkpoint included, precedes the join — and promises nothing, because
the baseline is already in hand.

## The path of one action

1. A guest turns a gameplay intent into a `CommandEnvelope` and sends it. Commands cover spawn, pickup,
   drop, destroy, update, transfer, container sync, cook, player status, carry, and enemy/fluid facts.
2. The host validates the frame and routes the decoded command through the admission seam in the
   Application layer (`KernelProtocolCommandHandler`).
3. The kernel checks epoch and idempotency, routes to the correct domain module, and produces either an
   accepted `CommittedBatch` or a typed `Rejection`.
4. An accepted batch is broadcast to every guest as a `CommittedBatchEnvelope`, and the host projects it
   into its own runtime world tables, remote clones and other projections.
5. Every guest applies the batch to its own replay kernel and projects the result. `Apply` is idempotent
   by `OperationId`, so a duplicate batch is ignored.

## Joining and catching up

A guest never replays the session from the beginning. It gets a checkpoint plus the journal tail after
it:

```text
Host: checkpoint at revision N
Host: checkpoint chunks
Host: batches N+1..M (journal tail)
Guest: restore checkpoint → apply tail → Ready(M)
Host: start normal Batch/Stream
```

When a guest notices a batch gap it sends a range request (`RequestRange` / `WireCommandKind.RangeRequest`).
If the requested range has already fallen out of the host's bounded journal window, the host sends a
fresh checkpoint instead of a range it can no longer serve. Either way the guest ends up at a revision
the host named and normal traffic resumes from there
(`KernelProtocolService.SendCheckpoint`, `RequestRange`, `HandleRangeRequest` in
`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`).

## State frequency layers

| Layer | Examples | Replication | Journal |
|---|---|---|---|
| Authoritative discrete state | ownership, death, container contents, trap triggers | reliable batch | yes |
| Convergent continuous state | position, velocity, aim, regional fluid volume | unreliable state stream | no |
| Presentation state | animation phase, local particles, non-critical sounds | local derivation | no |
| Checkpoint | full run/player/item/world-entities/enemy/fluid state | reliable chunks | separate save |

The sky visible through openings illustrates the distinction. The host commits one
`WireRunState.SkySample` (field 18) for the run. Each client renders the same sky colour
and rain setting with its own lighting and display preferences. A late join or Continue
recovers the original sample even after the terrain changes.

A stream may only update existing convergent fields. It may not create or destroy an aggregate, change
ownership or a container relation, or advance a key gameplay state machine — a value that can be dropped
must never decide who owns something. A terminal state that later logic depends on becomes a domain
event and rides a batch.

## The version check is the compatibility boundary

Both sides compare the protocol version during the join [handshake](glossary.md), and either side ends
the attempt when the numbers differ. That check is the whole compatibility story, and it does not depend
on the number moving: before the first official release the constant is a FROZEN baseline that no wire
change moves, so a pre-release wire change ships with its commit and its ticket instead of a number; from
that release each behavioral wire change bumps it in the same change. Either way the code never keeps an
old shape alive. The value lives in
`src/CasualtiesUnknownOnline.Runtime/Protocol/ProtocolVersion.cs` — that constant's own comment carries
the policy and the retired pre-release wire-change log, and this page deliberately restates no number.

The protocol's versioning rules:

- an explicit envelope version and checkpoint schema version;
- numeric event payload ids (`WireEventKind` carries the per-event discriminator);
- an unknown critical event is refused; an unknown non-critical presentation effect is ignored;
- golden wire contract tests.

## Error and recovery

| Failure | Handling |
|---|---|
| Command retransmission | return the original decision |
| Duplicate batch | silently idempotent by revision/operation id |
| Batch gap | request the journal range |
| Gap too large | resend a checkpoint |
| Invariant failure | do not commit; emit complete transaction diagnostics |
| Wrong epoch | drop — commands, batches and state streams by their envelope/batch epoch, a checkpoint chunk set by the run identity the host announced with its world-join instruction |
| Unknown critical payload | drop the frame and log; no automatic disconnect is implemented |
| Projection exception | the domain is marked dirty and rebuilt from the kernel read model by the main-thread pump (`ProjectionHealthCoordinator`); the committed batch is not rolled back |

## Command rejection

A refused command comes back as a `CommandEnvelope` carrying `WirePayloadType.CommandRejected` (and
`WireCommandKind.CommandRejected`) — not as its own frame type. This replaced the legacy dedicated
`NetMsg.ItemReject` frame; block-break drop refusal, for example, now uses
`RejectionReason.BlockAlreadyBroken`. If a message family used to have a dedicated rejection message,
that message is gone: the answer travels in the envelope that carried the question
(`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolCommandHandler.cs`,
`IKernelProtocolControl.cs`).

The answer also names the report it judged (`WireCommand.RefusedKind`), because one member can have several
reports in flight for the same item and they settle differently on its side — a refused pickup rolls back, a
refused console item-data write puts the item's recorded state back. A consumer must switch on it rather than
assume the item id identifies the report.

## Messages outside the envelopes

Not every frame is one of the four. Session and control traffic, world mutation and presentation,
character presentation, enemy snapshots and attacks, trade and chat, the mod API, and player-interaction
requests still use their own direct `NetMsg` frames. They are active single-path protocols, not a second
place where authoritative state lives: a gameplay fact other players must agree on belongs in a
committed batch, and anything only one receiver acts on can stay direct.

The ids below are the enum in `src/CasualtiesUnknownOnline.Runtime/Protocol/NetMsg.cs`, which is the
source of truth; the identifier is what code uses and the id is what the wire carries.

**Session control and membership**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 16 | `Handshake` | guest → host | protocol version, identity, mod list and an optional character-link proof in Steam sessions |
| 17 | `HandshakeAck` | host → guest | acknowledges each handshake or retry and assigns the voice link for this connection |
| 58 | `HandshakeAckAck` | guest → host | end-to-end confirmation; the host marks the member handshaken only on this |
| 18 | `SceneState` | host → guest | scene/loading state |
| 20 | `WorldJoin` | host → guest | start loading the world; carries the run identity checkpoint sets are validated against, and — when the host holds a run — promises the run-baseline checkpoint set sent right after it |
| 21 | `WorldReady` | host → guest | everyone finished loading — start playing |
| 32 | `PlayerJoin` | host → guest | self-activation plus roster announcement |
| 33 | `PlayerLeave` | host → guest | a synced member left |
| 110 | `WorldSnapshotComplete` | host → guest | the world-entry snapshot group is complete |
| 111 / 112 | `Kicked` / `Banned` | host → guest | this member was kicked / banned |
| 144 | `HostRules` | host → guest | the host's host-rule values, absolute: sent when the member's handshake completes, with the world-entry group and the 60 s repair group, and on every change while the session runs — a member refuses locally what the announced rules forbid, and the host checks the same thing behind it |
| 146 | `CheatPermissions` | host → guest | the host's cheat-permission roster, absolute: the Steam ids granted the cheat verbs, sent on the same four edges (admission, entry group, repair group, every grant/revoke) — a member refuses locally what the roster does not name, and the host judges the request behind it |
| 1 / 2 | `Ping` / `Pong` | both | diagnostics |

**Character state and presentation**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 37 | `CharacterData` | guest → host report, host → guest restore | the 1 Hz character snapshot; a restore also names the snapshot's world/layer stamp (a position from another layer is not applied) and whether it is a respawn |
| 53 | `HostCharacterData` | host → guest | the host's own 1 Hz character snapshot |
| 93 | `LimbStateEvent` | guest → host report, host → guest relay | a limb latch OR a client-judged injury changed the owner's limb/body state (the injury trigger is a rise in a limb's bleed); full post-event limb and health state; the host keeps its own two continuous blood values |
| 94 | `CharacterSound` | report plus relay | a one-shot action sound (gun fire also carries the recoil kick) |
| 113 | `CharacterAttackAnim` | report plus relay | the owner's attack animation replay |
| 114 | `CharacterLandingVisual` | report plus relay | the landing clip and dust replay |
| 120 | `CharacterRagdoll` | report plus relay | the owner's ragdoll pose |
| 121 | `WorldBloodSpawn` | report plus relay | a transient blood decal at a world position |
| 123 | `PlayerColorUpdate` | report plus relay | a cosmetic marker colour (no authority) |
| 124 | `LocationPing` | report plus relay | a transient UI location marker |

**World mutation, blocks and world events**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 40 | `BlockDamaged` | guest → host report, host → guest relay | partial block damage |
| 136 | `BlockDamageReport` | guest → host | the sender's cumulative damage per outstanding cell. Only the host supplies the material. |
| 41 | `WorldBlockState` | host → guest | Current-layer terrain. Each cell has separate foreground and decorative rows. Field 5 (`Background`) defaults to foreground. The host sends edited rows immediately, the full table on entry and changed rows during reconciliation. |
| 89 | `BlockDamageSnapshot` | host → guest | material and damage per cracked cell on entry, every 60 s and in replies to the sender. A reply with both values zero clears the crack. |
| 42 | `BlockPlaced` | report plus relay | a block write; the reporter's own echo acknowledges it |
| 51 | `BuildingEntityDamaged` | report plus relay | damage and hit effects. A moving target uses its host roster ID. A building uses its creation, placement or hit point. |
| 52 | `BuildingEntityOpened` | report plus relay | a crate/lock was opened |
| 55 | `EarthquakeStart` | host → guest | an earthquake began (duration); guests suppress their own quake |
| 57 | `KeypadCode` | host → guest | the keypad codes, generated host-side at world entry |
| 66 | `EntityEvent` | report plus relay | a triggered trap/mechanism event |
| 183 | `HazardMotion` | host → guest | The host sends the pose of a fan or scanner capsule using its mount or creation key. A sample can include rotor phase or a single bounce sound. Damage and drops travel separately. |
| 68 | `EntitySpawned` | report plus relay | a runtime world-entity creation |
| 69 | `GeyserStateSnapshot` | host → guest | the geysers' liquid types (world entry and 60 s resend) |
| 79 | `TrapLayoutSnapshot` | host → guest | the trap entities' authoritative positions |
| 106 | `RadiationLineState` | host → guest | the radiation line's active/time-gone state |
| 134 / 135 | `RuntimeEntitySnapshot` / `RuntimeEntityRejected` | host → guest / host → reporter | the absolute runtime-created entity table / the refusal that stops a pending re-report |
| 140 | `RunFacts` | host → guest | the run clock as read at the send point and the layer's radiation-timer accounting, stamped with the run-baseline generation (the receiver maps the reading onto its own world's base) |
| 141 | `ItemImpact` | host → guest | the authority's own world-item landing presentation (the drop clip, the landing block's step sound, the dust or a plush's squeak) at a position |
| 142 | `LayerAdvanceRequest` | guest → host | a member reached the end of the layer and chose to continue, stamped with its own kernel generation — the host drives the layer's advance when the stamp is the generation it is in |
| 156 | `ReentryRequest` | guest → host | a member the host's own world exit pulled into the menu asks to be taken back in; the host answers with the ordinary targeted `WorldJoin` and its run-baseline checkpoint, so the entry instruction is not a one-shot |
| 157 | `LayerDescent` | host → guest | generation, pod attempt, two-layer flag and optional target layer. Peers generate the same layer in parallel and wait for the host. |
| 173 | `TravelInstruction` | host → guest | a permitted teleport, flight or chip change scoped to the current generation and applied by the target's client |
| 174 | `StoryProgress` | guest → host | generation, scene, chip state, breach reading, door entry, escape and ending outcome, attributed to the actual sender |
| 175 | `StoryDecision` | host → guest | Party readiness, route split, departed members, attack permission, escape state and the players taking part in the shared transition. A separate list identifies those still watching. Going through the door and finishing the story remain distinct. |
| 176 | `GameplayInstruction` | host → guest | The host sends a permitted action to the selected player or each participant in the current layer, along with the issuer. |
| 181 | `CommandFeedback` | host → guest | Confirmed shared result for observers or a delayed response for the issuer. Each reader renders the original keys and values. Only the issuer receives errors. |
| 182 | `CommandApplied` | guest → host | One selected owner answers a travel or gameplay instruction (173 or 176) with its receipt ID and success flag. The host checks the sender, generation and deadline. |
| 177 | `LoadingParty` | host → guest | The players appearing on the loading screen, including those still entering the world. This list cannot release the start gate. |
| 184 | `CharacterReady` | guest → host | Confirm a character or withdraw a choice in the current menu. Zero withdraws the choice. The sender identifies the seat. |
| 185 | `PartyReadiness` | host → guest | The party, player names and confirmed choices for a fresh run. The host can cancel the wait until it commits the final selection before world entry. |
| 178 | `PlayerStrike` | attacker → host → target | One instant hit per sequence. The attacker selects the nearest clear limb. The host checks the rule, scene, identities and reported path. Only the original body applies the wound. |

**Fluid, world time and the tutorial**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 70 | `FluidRegion` | host → guest (unreliable) | absolute RLE grid rectangle, with adaptive changed-region updates and a full viewport on recenter or periodic recovery |
| 71 | `FluidInteraction` | report plus relay | a consumed fluid cell |
| 96 | `FluidPresentation` | host → guest | one water push or waterflow sound at a grid cell |
| 90 | `WorldTimeRequest` | guest → host | a locally applied speed and its origin (`Manual` or `ScriptedReset`) |
| 91 | `WorldTime` | host → guest | the authoritative world-time speed |
| 104 | `TutorialClawState` | host → guest (unreliable) | the tutorial-claw presentation snapshot (adaptive, sequence-gated) |

**Items and inventory**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 64 | `ItemIdWatermark` | both | guest → host the counter it allocated up to; host → guest the grant it must resume from |
| 65 | `CarriedInventory` | guest → host | the guest's carried inventory with self-assigned ids |
| 105 | `DynamiteExplosion` | report plus relay | a dynamite detonation (the terrain/building/item facts ride their own channels) |
| 186 | `HazardPulse` | report plus relay | A cryogenic core, gravity bag or keypad affects nearby bodies once. Only the item owner or the keypad user reports the effect. Rejoining restores the aftermath. |
| 97 | `PlayerInventoryTakeRequest` | guest → host | take one carried item from another in-world player |
| 125 / 126 | `RemoteInventoryIntentRequest` / `RemoteInventoryIntent` | guest → host / host → owner | one NATIVE inventory intent captured from the viewer's own drag release — the native call plus its operand ids — and its replay on the owner's real items, with the game's own guards, animations and sounds |

**Trade, speech and chat**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 72 | `TraderState` | host → guest | a trader's full authoritative state and stock (every interaction plus a reliable 5 s base fallback) |
| 73 | `TraderAction` | guest → host | a locally executed trader interaction |
| 115 | `TraderSwing` | report plus relay | a trader's hostile swing animation |
| 74 | `SpeechMsg` | report plus relay | one spoken bubble (the text is data: the speaker applied localization, random and distortion) |
| 109 | `Chat` | guest → host report, host → guest relay | one text-chat line |
| 179 | `VoiceFrame` | speaker → host → other listeners | One 20 ms mono Opus frame with the current link, speaker, stream and sequence. Steam uses unreliable delivery. IP direct uses TCP. |
| 180 | `VoiceMember` | host → guest | Reliable admission or departure of another speaker. The link and first permitted stream exclude speech from older connections. |

**Enemies and crafting**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 81 | `EnemySnapshot` | host → guest | the absolute enemy roster — one row per enemy (id, prefab, match hint, current state) stamped with the world/layer generation, with the runtime rows' creation key and tint in the detail list; an empty roster is authoritative |
| 83 | `EnemyAttack` | host → guest | the host announces the action and its sequence number for each enemy. Guard swings include facing and shots include muzzle, direction and reticle. Each client checks local contact. |
| 76 | `CraftReport` | report plus relay | one whole crafting operation: consumed/changed materials plus products |
| 77 | `RecipeUnlock` | report plus relay | a blueprint unlock |
| 139 | `RecipeUnlockSnapshot` | both | the unlocked recipe-index set (world entry, 60 s repair, and the answer that ends a guest's re-report) |

**Player interaction and medical operations**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 99 / 100 | `PlayerCarryStartRequest` / `PlayerCarryStopRequest` | guest → host | start/stop carrying an unconscious or dead in-world player |
| 102 | `PlayerHealRequest` | guest → host | use a carried medical item on another in-world player |
| 116 | `PlayerItemUseRequest` | guest → host | use a carried drink/food on another in-world player |
| 143 | `PlayerItemActionOutcome` | affected side → host | the item's own action ran on this client (the solid-food eat or the limb-tool use): what the item became, and whether the run consumed it |
| 118 / 119 | `PlayerPushRequest` / `PlayerPushResult` | guest → host / host → all | a push request and the authoritative force |
| 107 / 108 | `TraderRecruitRequest` / `TraderRecruitResult` | guest → host / host → target | recruit a dead player at a trader and the authoritative post-revive body state |
| 127–133 | `MedicalOperationStartRequest`, `StartAck`, `Update`, `State`, `EndRequest`, `EndCommitted`, `Cancel` | operator ↔ host ↔ clients | the medical operation session: host-owned registry, reservations, incremental progress, one terminal commit |
| 137 / 138 | `MedicalOperationTargetCheckRequest` / `Answer` | host → target / target → host | the target's own client answers whether its live body allows the operation start |
| 147 / 148 | `PlayerInventoryGiveRequest` / `PlayerInventoryGiveResult` | guest → host / host → requester | the console `/give` cheat verb: the member's request (one destination body, the item definition, the slot and the item's state as canonical SNBT) and the host's own answer (the created item and where it landed, or the refusal) — the item itself arrives through the ordinary inventory-transfer fact |
| 149 / 150 | `WorldSummonRequest` / `WorldSummonResult` | guest → host / host → requester | the console `/summon` cheat verb: the member's request (the type word — `item` or a prefab id — the prefab, the position that member's own scene resolved — pointer, body, random point or a literal point — the item state as canonical SNBT and the world/layer generation) and the host's own answer (the created item entity's id, or the refusal) — the created entity, animal or item entity arrives through its family's own report, and a stale layer stamp is refused by name |
| 151 / 152 / 153 | `HealResetRequest` / `HealResetInstruction` / `HealResetResult` | guest → host / host → owner / host → issuer | Target list and body operation, instruction ID, then immediate results or refusals. Remote bodies complete via 155 and 181. |
| 154 | `PlayerVitals` | host → guest | the host's continuous vitals row for one player: the body's blood volume, the body-level bleeding speed and each limb's bleed amount, at 10 Hz and unreliable (the next row repairs a lost one) — only the values the host owns; every event and terminal fact still belongs to the affected client, and the receiver applies the row to its own body. The same row answers a refused character report by naming the non-finite field the host refused it for |
| 155 | `HealResetApplied` | owner → host | The sender must own a matching pending instruction. A successful heal reports health, limbs and recovery details. The host verifies the three protected values against the reset table. A refusal or kill carries no body snapshot. Stale and duplicate reports have no effect. |
| 161 / 162 | `HostRuleChangeRequest` / `HostRuleChangeResult` | guest → host / host → requester | the console `/gamerule` cheat verb after the user's 2026-10-24 ruling: the member's request (the rule's census id and the canonical value text, which the host re-parses with its own grammar) and the host's own answer (the value its config entry holds after the write — read back, so a clamp or a refused write cannot be answered as if it had landed — or the refusal and its ground); the member's own config is never written, and the host's change edge announces the new set to every member (message 144) |
| 163 | `LayerAdvanceRefused` | host → requester | the host could not take that member's layer-advance request (message 142): no live world, or a regeneration already running. The member suppressed its own descent when it asked, so this line — carrying the host's own reason sentence — is the only way it learns the layer did not move |

**Mods and the kernel**

| Id | Message | Direction | What it carries |
|---|---|---|---|
| 75 | `ModMessage` | report plus relay | the shared mod-message frame: the sending mod's id, an optional mod-owned packet id (empty = the anonymous tunnel form) and the sending mod's own value |
| 86 / 87 | `ModCommandRequest` / `ModCommandResult` | guest → host / host → requester | host validation and execution of relayed mod or built-in commands, with a reply to the requester |
| 122 | `KernelEnvelope` | both | the four-envelope kernel protocol |

## Related reading

- [The four envelopes](../internals/envelope-protocol.md) — why the kernel is shaped this way
- [State streams and snapshots](../internals/state-and-snapshots.md) — how a stream becomes readable state
- [How a world is saved](../internals/save-archive.md) — what a checkpoint becomes on disk
- [Who decides what happens to a player](../internals/judgment-ownership.md) — which side decides before anything is sent
- [The mod API contract](mod-api.md) — the mod-facing messages in their contract
- [Glossary](glossary.md) — envelope, batch, checkpoint, state stream, epoch, revision, handshake

---

[Documentation](../README.md) > [Reference](README.md) > Protocol messages
