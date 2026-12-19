# Mod API capability map

[Documentation](../README.md) > [Reference](README.md) > Mod API capability map

---

Use this map to choose a CUO contract before reaching for game internals. It separates shipped surfaces from gaps; a gap is not a promise that the capability already works.

## Capability map

| Author task and lifecycle point | CUO surface today | Ownership and limits | Remaining foundation |
| --- | --- | --- | --- |
| Declare items, liquids, recipes, tiles, structures, buildings, moodles and statuses before the content binder runs. | `IModContent` and typed definition interfaces; the content catalog validates ids and registration. | A definition belongs to its declaring Mod. Runtime creation and authoritative world changes still use their corresponding framework operations. | Embedded asset loading and a general settings store are not framework contracts. Mod-local files remain Mod-owned. |
| Run custom item actions or attach behavior to authored buildings. | `IModItemActions`, effect APIs and `IModBuildingRuntime` prefab/instance hooks. The Game Adapter binds registered behavior types. | A Mod owns its behavior implementation. CUO does not pass Unity/game objects through Abstractions. | There is no general entity-component lifecycle contract for arbitrary items and world entities. Creation, update, removal and scene teardown need one shared owner before CUO can promise them. |
| Keep values between sessions, or keep data on a particular world object/item. | `IModState` persists a typed per-Mod table in the host's local configuration. `IModData` is process-local; `IModStatusRuntime` is process-local and keyed by player/body/limb. | Persistent `IModState` writes require the host and `WriteGameState`. Runtime shared values need explicit transport. | `IModState` is not part of a world archive and is not an entity/item save provider. There is no versioned per-entity capture/restore or deferred native binding contract. |
| Ask the host to make a gameplay decision and report the committed result. | `IModCommands` for host-handled requests; `IModPackets` for declared, typed messages with sender, direction and delivery rules. | Host owns shared world judgment. The guest requests; the host validates and applies. Framework payload and rate limits apply. | Each command still owns its meaning and validation. CUO does not infer gameplay rules from a Mod payload. |
| Read game facts or request reusable native operations. | `IModGameState` and curated `IModNativeApi` operations; spawn/placement services expose bounded typed operations. | Read models are snapshots. Native operations are explicit and permission-gated; arbitrary native objects are not exposed. | Add a native operation only when it has a reusable contract, authority rule, validation and failure behavior. Do not replace one Mod's patch with an unrestricted patch API. |
| Translate player-facing text and settings. | `IModLocalisation` resolves a Mod's own language catalogue. | Text is Mod-owned and selected for the local player's language. | There is no common player-settings UI/storage contract. A Mod may own its own settings until repeated needs justify a framework surface. |

## Local assembly patterns reviewed

The local `CUCoreLib.dll` exposes save-provider patterns for global and game-object state. The local `CasualtiesCraft.dll` uses versioned item/world save providers, deferred restoration for native item binding, custom content registration, and native `MonoBehaviour` building components. These are evidence of recurring extension tasks, not dependencies or code to copy into CUO.

CUO already supplies the host-authoritative command, typed packet, content, item-action, building-hook, status and curated native-operation surfaces described above. The principal confirmed gap is world-scoped Mod-owned persistence that participates in CUO's consistent cut, isolates malformed entries, and becomes available when the matching native entity is bound. Existing `IModState` must remain distinct: it survives independently of a particular world and does not follow item identity.

## Persistence contract requirements

A world-state contract must be owned by the host and the world archive transaction. It needs a stable Mod-owned key, a positive schema version, a bounded `ModValue`, deterministic capture at the host cut, and one-entry-at-a-time restore so one bad value cannot discard the kernel checkpoint or another Mod's data. Restore must make decoded values available without requiring the native object to exist yet; the Mod can bind them when its item/entity lifecycle callback receives the stable CUO identity. A new API must not expose save paths, archive bytes, Unity objects or host file access.

The local CUCoreLib/CasualtiesCraft review also shows a distinction CUO should preserve: persistence callbacks do not replace behavior lifecycle. Any future runtime behavior contract needs explicit creation, update, removal and scene/session teardown semantics, while the Game Adapter retains native bindings.

## Verification ownership

- Abstractions tests pin the public shape, permission and ownership rules.
- Runtime tests cover bounds, schema handling, isolation, duplicate identity, cut/restore ordering and session/world teardown.
- Game Adapter tests cover stable native identity and deferred binding without leaking game types into Abstractions.
- The bilingual guides and examples describe only contracts present in the current source.

## Related reading

- [The mod API contract](mod-api.md)
- [Mod state, data and status](mod-api-data.md)
- [Mod-authored gameplay behavior](mod-api-behavior.md)
- [Save mod data across sessions](../how-to/save-mod-data-across-sessions.md)
- [How the world archive works](../internals/save-archive.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod API capability map
