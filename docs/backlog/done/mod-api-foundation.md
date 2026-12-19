# Mod API foundation for richer extensions

- Status: Done — world/item persistence, capability boundaries and bilingual author guidance are implemented and verified.
- Priority: High
- Category: Mod API / architecture
- Source: Owner request (2026-12-18)
- Related: `../../en/reference/mod-api.md`, `../../en/reference/modification-policy.md`, `../../design/INDEX.md`, `mod-author-experience-expansion-goal.md`

## Design

- Start from [save and recovery](../../design/cross-cutting/saves-and-recovery.md) and [world objects](../../design/game/world-objects.md) (`docs/design/cross-cutting/saves-and-recovery.md`, `docs/design/game/world-objects.md`): persistent identity, host cut and restore ordering constrain this contract.
- [Authority and judgment](../../design/model/authority-and-judgement.md) (`docs/design/model/authority-and-judgement.md`) defines who may author shared world state.

## Problem

The public API already has useful typed surfaces for content, effects, state, runtime data, commands, networking, UI and selected native operations. A substantial gameplay extension still needs framework-owned ways to participate in item behavior, runtime object lifecycle, save/restore, recipe and building integration, assets/localization, and authority-safe multiplayer operations. Where those seams are absent or too narrow, a Mod can fall back to direct game references, Harmony patches, ad-hoc message payloads and hand-maintained persistence.

The goal is a coherent API foundation, not a translation of one extension's implementation. No unreleased Abstractions shape is protected for compatibility; contracts may be redesigned together with the Runtime, Game Adapter, tests, tools and documentation.

## Design work

Build a capability matrix from concrete extension patterns and the current CUO implementation. For each capability, record:

- the author's task and lifecycle point;
- the current API, if any, and what it does not cover;
- ownership and authority (local, owning client, host, or all peers);
- identity, validation, persistence and late-join/recovery behavior;
- the narrow public contract and the Game Adapter binding needed behind it;
- tests that prove the contract without relying on a particular Mod's source.

The initial capability review must cover:

- typed custom items, liquids, recipes, tiles, structures and buildings, including composition of authored behavior;
- attachable runtime behavior with explicit creation, update, removal and scene/session teardown semantics;
- per-item Mod-owned state with versioned capture, restore and corruption isolation; require a proven identity and lifecycle owner before proposing native binding for other objects;
- host-authoritative requests and typed reports/relays, with sender identity, direction, size/rate bounds and pending-request failure behavior;
- reusable native game operations and lifecycle hooks that replace repeated Harmony patches without exposing arbitrary game internals;
- embedded assets, localization and player-facing Mod settings where these are framework concerns rather than Mod-local implementation details.

## Non-goals

- Do not implement or port a separate Mod.
- Do not provide unrestricted Harmony or arbitrary native-object access as the default extension contract.
- Do not expose transport, game-thread, save-file or authority details without an explicit owner and failure contract.
- Do not keep a weak API shape merely because it is already public in this pre-release tree.

## Verification

- A checked-in capability matrix names the supported surface and explicit gaps.
- Each implemented contract has validation for registration, ownership, authority, invalid input, failure and teardown as applicable.
- The Abstractions, Runtime and Game Adapter contracts build and their focused suites pass together.
- The Mod API reference, examples and Chinese/English author guides describe the new lifecycle and limits before any separate Mod migration begins.

This foundation is ready when the supported tasks have typed CUO contracts and the capability map makes every remaining identity, lifecycle, asset and settings gap explicit. It does not claim that arbitrary native entities have a persistent identity or a Mod-owned component lifecycle.

## Evidence and design boundary

The local assembly review matched the decompiled trees to CUCoreLib 1.2.1.0 and CasualtiesCraft 1.4.0.0. CUCoreLib separates global, world, body, limb and item save providers behind a registry. The item provider receives a native `Item` and a location-derived key; the coordinator enumerates held slots, wearables and nested containers. CasualtiesCraft registers world and item providers. Its battery provider captures native component fields and defers the write until the restored item component is available. These patterns confirm the extension tasks, but their native-object and provider-payload contracts are not suitable for CUO Abstractions.

The current public API already exposes item identity through `IModItemState.InstanceId` and `IModGameState.TryGetItem`. The Runtime allocates IDs from per-account counters, stores them in the world item and character archive rows, scans both carriers on restore, and seeds the allocator high-water marks before the next allocation (`src/CasualtiesUnknownOnline.Runtime/Session/Items/ItemInstanceIds.cs`, `src/CasualtiesUnknownOnline.Runtime/Session/Persistence/WorldRestoreApplier.cs`, `src/CasualtiesUnknownOnline.GameAdapter/Items/ItemInstanceId.cs`). This is sufficient identity for data that follows an item through a CUO world save/continue; it is not an identity for every native world object.

The initial persistence contract is deliberately limited to two scopes:

- **World data** is keyed by a Mod-owned key and belongs to one CUO world.
- **Item data** is keyed by the existing item instance id plus a Mod-owned key. It follows that item through inventory, containment, limb application and world placement; it is not a generic entity key.
- **Ownership** stays with the host, which owns the archive cut. `IModState` remains the host-local, cross-world configuration table. Guests do not write the host's durable data; Mods that need live shared values use the existing typed messages and host commands. Persistence does not silently imply replication.
- **Schema and failures** are Mod-owned and explicit. Values use `ModValue` with bounded encoding. Each archived row is independently decoded so one malformed value cannot refuse the kernel checkpoint or another Mod's rows.
- **Boundaries**: no arbitrary Unity/native object access, no archive-path access, no generated universal entity id, and no automatic runtime component lifecycle. Item behavior can query its existing `InstanceId`; generic entity identity and create/update/remove/teardown hooks remain separate future work.

The archive format already reserves `mod-state/` (`SaveArchiveFormat.ModStateFolderName`) and decodes snapshot files entry-by-entry (`WorldSnapshotDecoder`). The implementation uses that archive path so Mod data is captured with the same consistent cut as the world, not a second file that can represent a different instant. A restore replaces the active world's table only after the selected archive has passed the normal restore checks.

`NetworkEntityId` and `EntityPosition` are not substituted for item identity: the former is session-scoped and the latter describes a generated/placed entity address, not a universal persistent identity. No common stable identity for arbitrary world entities has been found in the current code. The local `CUCoreLib`/`CasualtiesCraft` patterns are design evidence only; CUO will not depend on or copy either implementation.

## Implementation and verification

- Added experimental `IModWorldState` and `IModWorldItemData` without changing `IModState`: world values belong to one selected CUO world, and item values use only an existing CUO item instance id.
- Captured and restored both scopes in `mod-state/entries.json` as part of the normal world archive cut. Unknown Mod rows survive Continue; invalid and duplicate rows are isolated from the kernel checkpoint and other rows.
- Enforced host ownership, active-world scope, `WriteGameState`, existing item identity, key/value budgets and positive schema versions. Live sharing remains explicit through existing typed messages or host commands.
- Focused tests cover world replacement, host/guest permissions, invalid input, shared caps, item and world round-trip, archive corruption and duplicates, and preservation when the owning Mod is not loaded. Existing item-id coordinator tests cover archive identity carriers and allocator reseeding.
- Updated the capability map, state/data reference, save-data guide and both How-to indexes in Chinese and English. The docs describe arbitrary entity identity, native component lifecycle, embedded assets and shared player settings as gaps; no separate Mod was ported.
- `dotnet build CasualtiesUnknownOnline.slnx --no-restore`: passed with 0 warnings and 0 errors.
- `dotnet test CasualtiesUnknownOnline.slnx --no-restore`: normative gates 888/888 and functional tests 7819/7819 passed.
- `dotnet format CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore --verbosity quiet`: passed.

No owner approval was needed: the API reuses an existing persisted identity only where the source proves one, and explicitly declines to invent the missing general identity. Revisit this boundary only if CUO later adds a concrete generic entity identity and lifecycle owner.
