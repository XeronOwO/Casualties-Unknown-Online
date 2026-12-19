# Mod API foundation for richer extensions

- Status: Review — awaiting owner approval of the proposed cross-layer persistence contract.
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
- per-entity or per-item Mod-owned state with versioned capture, restore, deferred native binding and corruption isolation;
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

The API foundation is ready when an extension author can express the listed framework-owned tasks through typed CUO contracts without taking a dependency on an unrelated Mod or recreating its shared lifecycle and persistence infrastructure.

## Proposed architecture for approval

### Ownership and data path

- **Abstractions** defines a framework-neutral world-state provider contract. A provider declares its owning Mod, positive schema version and bounded value limits. Its records are keyed by an opaque, save-stable CUO object identity plus a Mod-owned key. The contract exposes neither Unity objects nor archive paths or bytes.
- **Runtime** owns provider registration, key uniqueness, validation, size limits, schema dispatch, world-scoped lifetime and per-record failure isolation. Existing `IModState` remains the host's per-Mod configuration store and is not repurposed.
- **Save archive** captures provider records as part of the host's consistent world cut under the reserved Mod-state archive area. Restore decodes records before native binding, so a provider can read pending data after its object is created.
- **Game Adapter** supplies the stable object identity and calls the binding/removal lifecycle when the corresponding native item or entity becomes available or is destroyed. The identity is distinct from `NetworkEntityId` and Unity instance ids; neither survives the required save/load boundary.
- **Replication** is host-authoritative. The host's world snapshot, including accepted Mod-owned records, is the source for guests and late joiners. Guests cannot write durable world records directly; they use existing typed host commands for requests. CUO remains responsible for validation, authority, snapshot delivery and failure reporting.

Each archive record is restored independently. A missing provider, unsupported schema or malformed value is isolated to that record and reported; it must not discard the kernel checkpoint or another Mod's state. Provider migration is explicit and versioned. World/entity data is removed with its owning CUO identity. Persistence callbacks do not double as per-frame behavior: runtime behavior creation, update, removal and scene teardown remain a separate lifecycle contract.

### Trade-offs and alternatives

This route provides a complete host-save and late-join story, but requires coordinated work in Abstractions, Runtime, world identity, archive capture/restore, multiplayer snapshots and Game Adapter binding. The current runtime `NetworkEntityId` is generation-scoped, so reusing it would produce orphaned or misbound records after reload. The alternative, a Mod-keyed world dictionary with no stable entity identity or object lifecycle, is cheaper but leaves Mods to rebuild the item/entity tracking that this foundation is meant to own. The proposal recommends the integrated provider contract; it does not copy CasualtiesCraft or CUCoreLib code.

### Approval gate

Before implementation, confirm or revise these defaults: (1) saved Mod world state is host-owned and included in guest/late-join world snapshots; (2) durable records bind through a new save-stable CUO identity rather than a runtime or Unity handle; and (3) persistence remains separate from attachable behavior lifecycle. Once approved, the ticket will be split into Abstractions, archive/runtime and adapter stages with focused tests for identity, migration, authority, recovery and teardown.
