# Protocol and Data Flow

This is the mechanism layer for the current typed-kernel architecture: the four
envelopes, how commands/batches/checkpoints/state streams flow, and how the
authority boundary is enforced on the wire.

Reading path: [domains.md](domains.md) → [protocol.md](protocol.md) →
[verification.md](../evidence/verification.md).

## Four production envelopes

The kernel protocol rides one existing transport frame (`NetMsg.KernelEnvelope`,
id 122) with a `ProtocolFrame` payload. The frame is designed to carry exactly one
envelope; the kind is explicit so receivers can reject unknown envelopes before
decoding the body. `ProtocolFrameValidator.TryValidate` rejects a frame that does
not carry exactly one envelope, a header that disagrees with the envelope kind,
and an unknown critical payload. `KernelProtocolService.HandleFrame` calls
`ProtocolFrameValidator.TryValidate(frame, sender, out var validationError)`
before dispatching to the host or guest path.

| Envelope | Direction | Meaning | Source |
|---|---|---|---|
| `CommandEnvelope` | Guest → Host; also Host → Guest for `CommandRejected` | Intent/native observation; command rejection feedback | `src/CasualtiesUnknownOnline.Protocol/Wire/CommandEnvelope.cs` |
| `CommittedBatchEnvelope` | Host → Guests | One atomic committed kernel batch | `src/CasualtiesUnknownOnline.Protocol/Wire/CommittedBatchEnvelope.cs` |
| `CheckpointEnvelope` | Host → Guest | One checkpoint chunk during join/reconnect/gap recovery | `src/CasualtiesUnknownOnline.Protocol/Wire/CheckpointEnvelope.cs` |
| `StateStreamEnvelope` | Host → Guests and Guest → Host | Convergent high-frequency field updates (player reports are guest→host) | `src/CasualtiesUnknownOnline.Protocol/Wire/StateStreamEnvelope.cs` |

The frame and enums:

- `ProtocolFrame` — `src/CasualtiesUnknownOnline.Protocol/Wire/ProtocolFrame.cs`
- `EnvelopeKind` — `src/CasualtiesUnknownOnline.Protocol/Wire/EnvelopeKind.cs`
- `EnvelopeHeader` — `src/CasualtiesUnknownOnline.Protocol/Wire/EnvelopeHeader.cs`
- Wire payload types — `src/CasualtiesUnknownOnline.Protocol/Wire/WirePayloadType.cs`

## KernelProtocolService

`KernelProtocolService` is the production protocol controller. It is bidirectional:
on the host it executes decoded commands and broadcasts committed batches; on the
guest it sends commands and dispatches incoming frames. It owns the host
journal and coordinates session reset. `GuestCheckpointReceiver` assembles
checkpoint chunks and restores the kernel. `GuestBatchReceiver` checks the
run epoch, acknowledges the guest's pending commands, buffers revision gaps,
and applies contiguous batches to the replay kernel. The receiver sends a
range request through the same guest command path as other commands.

- `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`
- `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolCommandHandler.cs`
- `src/CasualtiesUnknownOnline.Application/Kernel/GuestCheckpointReceiver.cs`
- `src/CasualtiesUnknownOnline.Application/Kernel/GuestBatchReceiver.cs`
- `src/CasualtiesUnknownOnline.Runtime/Session/Handlers/KernelEnvelopeHandler.cs`

## Normal data flow

CUO is a **pure star**: every frame travels between a guest and the host, no guest ever talks to another
guest, and the host is the authority for the world it simulates. Reliability follows one question —
**can the loss self-heal?** A stream, report or fact whose next tick, checkpoint or re-report repairs it
rides the unreliable path; the one that has no self-healing path is the one that pays for delivery.

### Guest → Host: command

A guest sends a `CommandEnvelope` for a gameplay intent (spawn, pickup, drop,
destroy, update, transfer, container sync, cook, player status, carry, enemy/fluid
facts). The envelope carries the common header (protocol version, run epoch,
sender, message id, operation id, payload type).

### Host: decide and commit

The host routes the decoded wire command through `KernelProtocolCommandHandler`
into `GameStateKernel.Execute`. The kernel:

1. checks epoch/idempotency,
2. routes to the correct domain module,
3. produces an accepted `CommittedBatch` or a typed `Rejection`,
4. broadcasts the accepted batch to guests with `CommittedBatchEnvelope`.

For accepted batches, the host also projects the batch into runtime world tables,
remote clones, and other projections.

### Host → Guests: committed batch

A batch is the only confirmation of authoritative state change. Guests apply it to
their replay kernel and then project it into their Unity world/remote clones. The
kernel `Apply` path is idempotent by `OperationId`; a duplicate batch is ignored.

### Host → Guest: checkpoint + journal tail

Join/reconnect uses a checkpoint plus the journal tail after it:

```text
Host: checkpoint at revision N
Host: checkpoint chunks
Host: batches N+1..M (journal tail)
Guest: restore checkpoint → apply tail → Ready(M)
Host: start normal Batch/Stream
```

If a batch gap exists, the guest sends a range request (`RequestRange` /
`WireCommandKind.RangeRequest`). If the range exceeds the host's journal window,
the host resends a checkpoint. See `KernelProtocolService.SendCheckpoint`,
`KernelProtocolService.RequestRange`, and `KernelProtocolService.HandleRangeRequest`
(`src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`).

Periodic world-entry invitations mark their checkpoint chunks with
`EntryRetry`. A guest can skip that set after successfully restoring the
same run and revision for the current entry. An accepted invitation that
requires a baseline opens a new entry even when the revision is unchanged.
Entry snapshot groups, range recovery, periodic repair and run rebaselines
still restore through the normal checkpoint path.

### Host → Guests: state stream

Continuous, high-frequency fields ride `StateStreamEnvelope` (player/enemy
streams, item moves, item snapshots, world-item snapshot streams). The stream is
unreliable by design; the next stream tick or a checkpoint self-heals. A stream
may only update existing convergent fields — it may not create/destroy aggregates
or change ownership.

- Item moves / item snapshots: `KernelProtocolService.BroadcastStateStream*` / `BroadcastItemStateStream*`
- Player/enemy streams: `src/CasualtiesUnknownOnline.Runtime/Session/EntitySync/PlayerStreamExchange.cs`
- Stream wire shape: `src/CasualtiesUnknownOnline.Protocol/Wire/WireStateStream.cs`

One standalone, per-player message also rides the unreliable channel outside the stream envelope:
`NetMsg.PlayerVitals` (154, host → that player's client, 10 Hz) carries the host-computed continuous
bleeding values the player's own client applies to its own body. It is an absolute row, and the next
row 100 ms later repairs a lost one, so it needs neither the stream's sequence gate nor a checkpoint.
Its policy and fallback live in the sync-coverage matrix row P3; the direction and the sender check
are in `PlayerVitalsHandler`.

## Common header fields

All envelopes share `EnvelopeHeader` fields:

```text
ProtocolVersion
RunEpoch
SenderId
MessageId
OperationId (when applicable)
BaseGlobalRevision
PayloadType
```

## Fields whose zero is legal

Protobuf writes no field whose value equals the type's default, so a message that stores a real
zero directly loses it and the receiver keeps its own initializer. Every limb operand on the wire
therefore stores `index + 1` and reads zero back as "no limb" (-1): `PlayerHealRequestMsg`,
`PlayerItemUseResultMsg`, `RemoteInventoryIntentMsg`, and the five medical-operation messages
through `MedicalLimbWire` (`MedicalOperationStartRequestMsg`, `MedicalOperationTargetCheckRequestMsg`,
`MedicalOperationStartAckMsg`, `MedicalOperationStateMsg`, `MedicalOperationEndCommittedMsg`).
Measured 2026-11-18: a shrapnel start on limb 0 reached the target's body check as limb -1 and was
refused with "Target limb not found".

## State frequency layers

| Layer | Examples | Replication | Journal |
|---|---|---|---|
| Authoritative discrete state | ownership, death, container contents, trap triggers | reliable Batch | yes |
| Convergent continuous state | position, velocity, aim, regional fluid volume | unreliable State Stream | no |
| Presentation state | animation phase, local particles, non-critical sounds | Effect/local derivation | no |
| Checkpoint | full Run/Player/Item/WorldEntities/Enemy/Fluid | reliable chunks | separate save |

Continuous streams may not create/destroy aggregates, change ownership or container
relations, or advance a key gameplay state machine. They may only update convergent
fields on existing objects. Terminal states that affect later logic must become
domain events.

The separately installed acceptance plug-in may shape the IP-direct link for a test
(`CasualtiesUnknownOnline.Acceptance/NetConditionsFixture.cs`). It delays an outbound
payload or suppresses an unreliable payload before framing; the ordinary transport
still frames and sends the delivered payload unchanged. No shaping code is registered
or shipped in the player package. The profile is neither negotiated nor persisted.

## Versioning

The current protocol uses:

- explicit envelope version, checkpoint schema version;
- numeric Event payload IDs;
- hard reject unknown critical Events;
- ignore unknown non-critical presentation Effects;
- golden wire contract tests.

See `src/CasualtiesUnknownOnline.Protocol/Versioning/`,
`src/CasualtiesUnknownOnline.Protocol/Wire/WireEventKind.cs` (per-event numeric
discriminator), and `src/CasualtiesUnknownOnline.Protocol/Wire/WirePayloadType.cs`
(payload-type discriminator).

## Error and recovery

| Failure | Handling |
|---|---|
| Command retransmission | return the original decision |
| Duplicate Batch | silently idempotent by revision/operation |
| Batch gap | request journal range |
| Gap too large | resend checkpoint |
| Invariant failure | do not commit; output complete transaction diagnostics |
| Wrong epoch | drop; old run must not pollute new run — commands, batches and state streams by the envelope/batch epoch, and a checkpoint chunk set by the run identity the host announced with its world-join instruction (`WorldJoinMsg.RunEpoch`), which is refused BEFORE a chunk is buffered |
| Unknown critical payload | drop the frame and log (`ProtocolFrameValidator.TryValidate` at `KernelProtocolService.HandleFrame`); no automatic disconnect is implemented |
| Projection exception | the domain is marked dirty and rebuilt from the kernel read model by the main-thread pump (`ProjectionHealthCoordinator`); the committed batch is not rolled back |
| Unknown or wrong-direction `NetMsg` id | the direction registry is fail-closed: `NetMessageRegistry` carries one `NetMessageDirection` per `[PacketHandler]`, an unregistered id is refused before it is encoded, and a registered id arriving in the wrong direction is refused on receive |

## Command rejection

A rejected command is returned as a `CommandEnvelope` with
`WirePayloadType.CommandRejected` (and `WireCommandKind.CommandRejected`). This
replaced the legacy dedicated `NetMsg.ItemReject` frame. Block-break drop refusal,
for example, now uses `RejectionReason.BlockAlreadyBroken`.

- `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolCommandHandler.cs`
- `src/CasualtiesUnknownOnline.Application/Kernel/IKernelProtocolControl.cs`
- `docs/decisions/active.md` #158

## Save / persistence

The save path is a projection of the authoritative checkpoint:

- The production save path is the **CUO world archive** of
  `docs/architecture/save-archive-format.md` (decisions 162–169), implemented
  under `src/CasualtiesUnknownOnline.Runtime/Persistence/`. The layer advance the
  kernel commits (`ItemKernelAuthority.BatchCommitted` carrying a
  `RunAdvancedEvent`) writes a layer-end cut; the host's `/save` command and its
  deliberate menu return ARM a mid-run cut that the Game Adapter pump takes at its
  frame-end seam (`SaveCutSeam`, decision 167), where the transient policy decides
  whether the cut may be taken yet. The host's Continue entry restores the
  selected world, and CUO never reads or writes the native `save.sv`
  (`SaveSystemTryLoadGamePatch` blocks the native load).
- The host commits `RunEndingDecided` on the surface layer before playback. The
  reliable kernel batch carries the aggregate ending and the sorted personal
  Merc-route Steam-ID set in `WireRunState` with the same epoch, layer and seed.
  Journal replay and kernel checkpoints carry both to guests, and a frame-end
  `Ending` cut saves them in the archive. Each client plays the native sequence
  selected by its identity. The normal route's descent waits at the shared story
  barrier until the Merc receipt and every normal-route reader finish, then one
  layer advance moves the party into the lab.
- `WireRunState.EndlessLoops` (12) carries the native Blue Heart loop count at generation.
  `IsMercRun` (13) is the host's route when this layer was generated. Chip distribution and the
  modifier pool use that value on entry, Continue and reconnect.
  `MercenaryEndingPlayers` (17) records the stable identities assigned to the
  personal Merc sequence at the surface exit.
- `WireRunState.WorldSeed` (20), `GenerationSeason` (21) and `GeneratorVersion` (22)
  belong to the whole run. The host retains them on descent. A checkpoint
  carries both the public code and the layer's native state. A missing or
  unsupported generator revision or unknown season invalidates the run before
  replay. See [world generation](../design/game/worldgen-and-layers.md).
- `WireRunState.SkySample` (18) carries the first four bytes of the original host generation
  state as a little-endian unsigned integer. Its low and high halves select the wall-hole
  gradient and rain respectively. A layer advance retains both. Checkpoints and saves carry
  the same value. Lighting and display preferences remain local.
- `LayerModifierDecided` commits the host's draw in `WireRunState.ModifierIndex` (14) and
  `ModifierInitializationState` (15). A miss has index -1 and the random state immediately after
  the roll. An absent index means no decision. Guests resume at the native draw once per generation.
  Field 23 records the Dry exception for a Dune host. A true value requires a Dry draw.
  Guests apply that choice before the first fluid update regardless of their own character.
  `MercenaryActivator` (16) identifies the scanner winner on this layer.
- A completed ground census travels reliably as `WorldItemsSnapshotStream` to handshaken guests.
  `ItemSnapshotStream` carries the current table reliably on entry and periodically to in-world peers.
  Both can contain zero items. A loading host withholds the table until generation or restore finishes.
- `WorldParamsService.CaptureAtBoundary` reads the live loot and trap rarity multipliers once per layer.
  The run baseline carries both so every peer generates with the same distribution (decision 169).
- `WorldSnapshotEncoder`/`WorldSnapshotDecoder` map `GameCheckpoint` to and from
  the archive's per-domain files; the domain payloads are the same wire DTOs a
  late-joining guest receives, so a restored host holds what a join would have
  given it.
- `GameCheckpoint.RandomStreams` exists in the data model and round-trips through
  wire, but no production domain populates it — the decision was re-verified with
  S3.3 (no domain's restore decision consumes a stream, and keypad/geyser values
  are carried as DECIDED values instead), so the encoder's refusal guard stays: a
  non-empty stream set refuses the cut rather than writing a payload with no file
  to restore it from (decision 168).
- The retired protobuf single-file store (`KernelSaveFileStore`, `KernelSaveFile`,
  `SaveHeader`) was deleted with S2: it had no production caller, and keeping it
  would have left two competing disk shapes for one checkpoint.

Sources:

- `src/CasualtiesUnknownOnline.Runtime/Persistence/WorldSnapshotEncoder.cs`
- `src/CasualtiesUnknownOnline.Runtime/Persistence/WorldSnapshotDecoder.cs`
- `src/CasualtiesUnknownOnline.Runtime/Session/Persistence/WorldSaveService.cs`
- `src/CasualtiesUnknownOnline.Runtime/Session/Persistence/WorldTransientPolicy.cs`
- `src/CasualtiesUnknownOnline.GameState/GameCheckpoint.cs`

## Non-kernel direct NetMsg families

Not every frame travels through the four envelopes. Session/control, world
mutation/presentation, character presentation, enemy snapshot/attack, trade/chat,
Mod API, player-interaction requests, and item id/starting inventory still use
direct `NetMsg` frames. These are active single-path protocols, not a second
authoritative store for kernel-owned facts. The full classification table is in
`docs/evidence/selfchecks/architecture/phase-e-legacy-inventory-selfcheck.md` (Direct NetMsg
classification).

## Evidence

- Four-envelope wire types: `src/CasualtiesUnknownOnline.Protocol/Wire/`
- Per-event discriminator: `src/CasualtiesUnknownOnline.Protocol/Wire/WireEventKind.cs`
- Range request/recovery: `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`
- Kernel protocol transport: `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolService.cs`
- Command execution/rejection: `src/CasualtiesUnknownOnline.Application/Kernel/KernelProtocolCommandHandler.cs`
- Transport entry: `src/CasualtiesUnknownOnline.Runtime/Session/Handlers/KernelEnvelopeHandler.cs`
- Save/checkpoint: `src/CasualtiesUnknownOnline.Runtime/Session/Persistence/WorldSaveService.cs`
- Guest→host player stream: `src/CasualtiesUnknownOnline.Runtime/Session/EntitySync/PlayerStreamExchange.cs`
- Phase C self-check: `docs/evidence/selfchecks/architecture/phase-c-protocol-core-selfcheck.md` (historical)
